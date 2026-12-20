using System.Collections.Generic;
using TopCorner.Core;
using TopCorner.Core.Match;
using TopCorner.Core.Online;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// One friend match over a link. The host runs the real match and sends what it looks like about 20 times
    /// a second; the guest sends its controls about 30 times a second and draws the host's match, blended
    /// between packets. Everything here runs on the main thread, once per frame.
    /// </summary>
    public sealed class OnlineMatch
    {
        public const float SnapshotRate = 20f;
        public const float InputRate = 30f;
        /// <summary>The guest draws the match this far behind the newest packet, so there's usually one to blend towards.</summary>
        public const float Delay = 0.12f;
        public const float Timeout = 10f;
        /// <summary>Both clubs play at this strength, so the better player wins.</summary>
        public const float EvenRating = 0.85f;

        readonly INetLink _link;
        readonly EventLog _log = new EventLog();
        readonly EventFeed _feed = new EventFeed();
        readonly InputSender _sender = new InputSender();
        readonly InputReceiver _receiver = new InputReceiver();
        readonly List<SnapshotFrame> _frames = new List<SnapshotFrame>();
        uint _snapSeq;
        float _sendTimer;
        float _silence;
        float _renderTime = -1f;
        bool _sentHello;
        MatchInput _guestInput;

        readonly Club _mine;

        readonly int _rating;
        readonly string _playerId;

        public OnlineMatch(INetLink link, bool host, Club mine, bool stranger = false, int rating = SkillRating.Start, string playerId = "")
        {
            _rating = rating;
            _playerId = playerId ?? "";
            _link = link;
            IsHost = host;
            _mine = mine;
            Stranger = stranger;
        }

        /// <summary>
        /// A random opponent rather than a friend. Their club keeps its colours, but its name and code are
        /// replaced, because a stranger's typed-in name could be anything.
        /// </summary>
        public bool Stranger { get; }

        public bool IsHost { get; }
        /// <summary>The team this phone plays: the host is the home side, the guest the away side.</summary>
        public int Team => IsHost ? 0 : 1;
        /// <summary>The friend's hello, once it has arrived.</summary>
        public HelloMessage Friend { get; private set; }
        /// <summary>The friend has a build that can't play this one.</summary>
        public bool VersionMismatch => Friend != null && Friend.Version != HelloMessage.Protocol;
        public bool FriendLeft { get; private set; }
        /// <summary>The other player turned this match down (they blocked us, or are avoiding us). Their id, if they sent it.</summary>
        public bool FriendBusy { get; private set; }
        /// <summary>The other player has checked our hello and will play.</summary>
        public bool FriendReady { get; private set; }
        bool _saidReady;
        public string BusyId { get; private set; }

        /// <summary>The other player's id: the one the lobby service reported if known, else the one they sent.</summary>
        public string FriendId => _link.PeerId ?? (string.IsNullOrEmpty(Friend?.PlayerId) ? null : Friend.PlayerId);

        /// <summary>Which match this is: 0, then one more after each rematch. Snapshots from another round are ignored.</summary>
        public int Round { get; private set; }
        /// <summary>This phone has asked for a rematch.</summary>
        public bool WantRematch { get; private set; }
        /// <summary>The other phone has asked for a rematch.</summary>
        public bool FriendWantsRematch { get; private set; }
        /// <summary>Both asked: start the next match.</summary>
        public bool RematchReady => WantRematch && FriendWantsRematch && !FriendLeft;
        public bool Lost => _silence > Timeout || _link.State == LinkState.Failed || (_link.State == LinkState.Closed && !FriendLeft);
        /// <summary>The guest has a frame of the host's match to draw.</summary>
        public bool HasFrame => _frames.Count > 0;

        /// <summary>The two clubs, the host's at home. Both phones build the same pair.</summary>
        public MatchConfig Config()
        {
            Club me = HelloMessage.For(_mine).ToClub(IsHost ? "P1" : "P2", Clubs.Home, EvenRating);
            Club friend = Friend.ToClub(IsHost ? "P2" : "P1", Clubs.Opponents[1], EvenRating);
            if (Stranger)
            {
                friend.Name = "Online Rival";
                friend.Short = "RIV";
            }
            return new MatchConfig
            {
                Home = IsHost ? me : friend,
                Away = IsHost ? friend : me,
                AwayHuman = true,
                HoldPauses = false,
                SwipeSetPieces = false,
            };
        }

        /// <summary>Call every frame, before stepping or drawing.</summary>
        public void Pump(float udt)
        {
            _link.Tick();
            if (_link.State == LinkState.Connected && !_sentHello)
            {
                _link.Send(HelloMessage.For(_mine, _rating, _playerId).ToBytes(), true);
                _sentHello = true;
            }
            _silence += udt;
            byte[] m;
            while ((m = _link.Receive()) != null)
            {
                _silence = 0f;
                if (m.Length == 0) continue;
                switch ((NetMsg)m[0])
                {
                    case NetMsg.Hello:
                        Friend ??= HelloMessage.FromBytes(m, m.Length);
                        break;
                    case NetMsg.Input:
                        if (IsHost && InputPacket.TryRead(m, m.Length, out InputPacket p)) _receiver.Receive(p);
                        break;
                    case NetMsg.Snapshot:
                        if (!IsHost) Keep(SnapshotFrame.FromBytes(m, 1, m.Length - 1));
                        break;
                    case NetMsg.Bye:
                        FriendLeft = true;
                        break;
                    case NetMsg.Ready:
                        FriendReady = true;
                        break;
                    case NetMsg.Busy:
                        FriendBusy = true;
                        BusyId = m.Length > 1 ? PlayerBlocks.Clean(System.Text.Encoding.UTF8.GetString(m, 1, m.Length - 1)) : null;
                        break;
                    case NetMsg.Rematch:
                        if (m.Length >= 2 && m[1] == (byte)(Round + 1)) FriendWantsRematch = true;
                        break;
                }
            }
        }

        // ------------------------------------------------------------------ host

        /// <summary>The guest's controls for one match step.</summary>
        public MatchInput AwayInput() => _receiver.Step();

        /// <summary>Remembers this step's events so the next snapshots carry them.</summary>
        public void Record(List<MatchEvent> events) => _log.Add(events);

        /// <summary>Sends the match to the guest when it's time.</summary>
        public void SendSnapshot(MatchSim sim, float udt)
        {
            _sendTimer += udt;
            if (_sendTimer < 1f / SnapshotRate) return;
            _sendTimer = Mathf.Min(_sendTimer - 1f / SnapshotRate, 1f / SnapshotRate);
            byte[] frame = sim.Capture(++_snapSeq, _log.Recent, (byte)Round).ToBytes();
            var msg = new byte[frame.Length + 1];
            msg[0] = (byte)NetMsg.Snapshot;
            System.Buffer.BlockCopy(frame, 0, msg, 1, frame.Length);
            _link.Send(msg, false);
        }

        // ------------------------------------------------------------------ guest

        /// <summary>Collects this frame's controls and sends them when it's time. Presses are never lost between sends.</summary>
        public void SendInput(in MatchInput input, float udt)
        {
            _guestInput.Move = input.Move;
            _guestInput.Sprint = input.Sprint;
            _guestInput.ShootHeld = input.ShootHeld;
            _guestInput.PressHeld = input.PressHeld;
            _guestInput.Pass |= input.Pass;
            _guestInput.Through |= input.Through;
            _guestInput.Tackle |= input.Tackle;
            _guestInput.Switch |= input.Switch;
            _sendTimer += udt;
            if (_sendTimer < 1f / InputRate) return;
            _sendTimer = Mathf.Min(_sendTimer - 1f / InputRate, 1f / InputRate);
            _link.Send(_sender.Next(_guestInput).ToBytes(), false);
            _guestInput.Pass = _guestInput.Through = _guestInput.Tackle = _guestInput.Switch = false;
        }

        void Keep(SnapshotFrame f)
        {
            if (f == null || f.Round != (byte)Round) return; // a late packet from the last match
            if (_frames.Count > 0 && (int)(f.Seq - _frames[_frames.Count - 1].Seq) <= 0) return;
            _frames.Add(f);
            if (_frames.Count > 30) _frames.RemoveAt(0);
        }

        /// <summary>Makes the guest's match look like the host's, a little behind, and puts new events in sim.Events.</summary>
        public void Show(MatchSim sim, float udt)
        {
            if (_frames.Count == 0) return;
            SnapshotFrame newest = _frames[_frames.Count - 1];
            float target = newest.Time - Delay;
            if (_renderTime < 0f || Mathf.Abs(_renderTime - target) > 0.6f) _renderTime = target;
            else
            {
                // Run a touch fast or slow to stay the same distance behind.
                float drift = Mathf.Clamp((target - _renderTime) * 0.5f, -0.1f, 0.1f);
                _renderTime += udt * (1f + drift);
            }

            SnapshotFrame a = _frames[0], b = newest;
            for (int i = 0; i < _frames.Count - 1; i++)
            {
                if (_frames[i].Time <= _renderTime && _frames[i + 1].Time >= _renderTime)
                {
                    a = _frames[i];
                    b = _frames[i + 1];
                    break;
                }
            }
            if (_renderTime >= newest.Time) a = b = newest;
            float span = b.Time - a.Time;
            float t = span > 1e-4f ? (_renderTime - a.Time) / span : 1f;
            sim.ApplyFrame(a, b, t);

            // Events as soon as they arrive: a sound a tenth of a second early beats a missed one.
            foreach (SnapshotFrame f in _frames) _feed.Take(f.Events, sim.Events);
            while (_frames.Count > 2 && _frames[1].Time < _renderTime) _frames.RemoveAt(0);
        }

        // ------------------------------------------------------------------ rematch

        /// <summary>Asks for another match. It starts once the other phone asks too.</summary>
        public void AskRematch()
        {
            if (WantRematch || FriendLeft) return;
            WantRematch = true;
            _link.Send(new[] { (byte)NetMsg.Rematch, (byte)(Round + 1) }, true);
        }

        /// <summary>Moves on to the next round. Call when RematchReady, then build the new match.</summary>
        public void StartRematch()
        {
            Round++;
            WantRematch = FriendWantsRematch = false;
            _frames.Clear();
            _renderTime = -1f;
            _sendTimer = 0f;
        }

        // ------------------------------------------------------------------ end

        /// <summary>Accepts the other player. Sent once.</summary>
        public void SayReady()
        {
            if (_saidReady) return;
            _saidReady = true;
            _link.Send(new[] { (byte)NetMsg.Ready }, true);
        }

        /// <summary>Turns this player down before kick-off, so their phone quietly searches again and skips us.</summary>
        public void SayBusy()
        {
            byte[] id = System.Text.Encoding.UTF8.GetBytes(_playerId);
            var msg = new byte[id.Length + 1];
            msg[0] = (byte)NetMsg.Busy;
            System.Buffer.BlockCopy(id, 0, msg, 1, id.Length);
            _link.Send(msg, true);
            _link.Tick();
        }

        /// <summary>Tells the friend we're leaving and hangs up.</summary>
        public void Leave()
        {
            if (_link.State == LinkState.Connected)
            {
                _link.Send(new[] { (byte)NetMsg.Bye }, true);
                _link.Tick();
            }
            _link.Close();
        }
    }
}
