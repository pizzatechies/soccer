using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using TopCorner.Core.Data;
using TopCorner.Core.Match;

namespace TopCorner.Core.Online
{
    /// <summary>The first byte of every message between two phones in a friend match.</summary>
    public enum NetMsg : byte
    {
        Hello = 1,
        Input = 2,
        Snapshot = 3,
        Bye = 4,
        /// <summary>Two bytes: the message, then the round the sender wants to play next.</summary>
        Rematch = 5,
        /// <summary>"I won't play you": the sender has blocked this player, or is avoiding them. Then the sender's player id.</summary>
        Busy = 6,
        /// <summary>"I'll play you": sent after checking the other player's hello. A match starts once both phones are ready.</summary>
        Ready = 7,
    }

    /// <summary>
    /// The guest's controls as sent to the host. Buttons that are pressed once (pass, through ball, tackle,
    /// switch) travel as running counts, so a press still arrives when the packet that first carried it is lost.
    /// </summary>
    public struct InputPacket
    {
        public uint Seq;
        public float MoveX, MoveZ;
        public bool Sprint, ShootHeld, PressHeld;
        public byte Passes, Throughs, Tackles, Switches;

        public byte[] ToBytes()
        {
            var b = new byte[14];
            b[0] = (byte)NetMsg.Input;
            BitConverter.TryWriteBytes(new Span<byte>(b, 1, 4), Seq);
            b[5] = (byte)(sbyte)Math.Round(Math.Clamp(MoveX, -1f, 1f) * 127f);
            b[6] = (byte)(sbyte)Math.Round(Math.Clamp(MoveZ, -1f, 1f) * 127f);
            b[7] = (byte)((Sprint ? 1 : 0) | (ShootHeld ? 2 : 0) | (PressHeld ? 4 : 0));
            b[8] = Passes;
            b[9] = Throughs;
            b[10] = Tackles;
            b[11] = Switches;
            return b;
        }

        public static bool TryRead(byte[] b, int count, out InputPacket p)
        {
            p = default;
            if (b == null || count < 12 || b[0] != (byte)NetMsg.Input) return false;
            p.Seq = BitConverter.ToUInt32(b, 1);
            p.MoveX = (sbyte)b[5] / 127f;
            p.MoveZ = (sbyte)b[6] / 127f;
            p.Sprint = (b[7] & 1) != 0;
            p.ShootHeld = (b[7] & 2) != 0;
            p.PressHeld = (b[7] & 4) != 0;
            p.Passes = b[8];
            p.Throughs = b[9];
            p.Tackles = b[10];
            p.Switches = b[11];
            return true;
        }
    }

    /// <summary>The guest's side: turns this frame's controls into the next packet, counting presses.</summary>
    public sealed class InputSender
    {
        InputPacket _p;

        public InputPacket Next(in MatchInput input)
        {
            _p.Seq++;
            _p.MoveX = input.Move.X;
            _p.MoveZ = input.Move.Z;
            _p.Sprint = input.Sprint;
            _p.ShootHeld = input.ShootHeld;
            _p.PressHeld = input.PressHeld;
            if (input.Pass) _p.Passes++;
            if (input.Through) _p.Throughs++;
            if (input.Tackle) _p.Tackles++;
            if (input.Switch) _p.Switches++;
            return _p;
        }
    }

    /// <summary>
    /// The host's side: keeps the newest packet and hands the match one step of input at a time. A press
    /// counted in a packet comes out as exactly one pressed step, however many packets were lost or repeated.
    /// </summary>
    public sealed class InputReceiver
    {
        InputPacket _last;
        bool _any;
        byte _passes, _throughs, _tackles, _switches;

        public bool HasInput => _any;

        public void Receive(in InputPacket p)
        {
            if (_any && (int)(p.Seq - _last.Seq) <= 0) return; // old or repeated
            if (!_any)
            {
                // Presses made before the first packet arrived don't count.
                _passes = p.Passes;
                _throughs = p.Throughs;
                _tackles = p.Tackles;
                _switches = p.Switches;
            }
            _last = p;
            _any = true;
        }

        /// <summary>The input for one match step. Call once per step.</summary>
        public MatchInput Step()
        {
            var i = new MatchInput();
            if (!_any) return i;
            var move = new Vector3(_last.MoveX, 0f, _last.MoveZ);
            if (move.LengthSquared() > 1f) move = Vector3.Normalize(move);
            i.Move = move;
            i.Sprint = _last.Sprint;
            i.ShootHeld = _last.ShootHeld;
            i.PressHeld = _last.PressHeld;
            i.Pass = Take(ref _passes, _last.Passes);
            i.Through = Take(ref _throughs, _last.Throughs);
            i.Tackle = Take(ref _tackles, _last.Tackles);
            i.Switch = Take(ref _switches, _last.Switches);
            return i;
        }

        static bool Take(ref byte used, byte sent)
        {
            if (used == sent) return false;
            used++;
            return true;
        }
    }

    /// <summary>The host's record of recent events. Each snapshot carries the last few, so a lost packet loses none.</summary>
    public sealed class EventLog
    {
        public const int Window = 24;
        readonly List<NumberedEvent> _recent = new List<NumberedEvent>();
        uint _next = 1;

        public IReadOnlyList<NumberedEvent> Recent => _recent;

        public void Add(IEnumerable<MatchEvent> events)
        {
            foreach (MatchEvent e in events)
            {
                _recent.Add(new NumberedEvent { Seq = _next++, Event = e });
                if (_recent.Count > Window) _recent.RemoveAt(0);
            }
        }
    }

    /// <summary>The guest's side: lets each event through once, in order.</summary>
    public sealed class EventFeed
    {
        uint _seen;

        public void Take(IEnumerable<NumberedEvent> events, List<MatchEvent> into)
        {
            foreach (NumberedEvent e in events)
            {
                if (e.Seq <= _seen) continue;
                _seen = e.Seq;
                into.Add(e.Event);
            }
        }
    }

    /// <summary>The first message each phone sends: game version and the club it brings.</summary>
    public sealed class HelloMessage
    {
        /// <summary>Raise this when a change means two builds can't play each other.</summary>
        public const int Protocol = 4;

        public int Version = Protocol;
        public string Name, Short, Kit, Trim, Shorts, KeeperKit;
        /// <summary>The sender's PLAY ONLINE skill rating. Read it through SkillRating.Clamp.</summary>
        public int Rating = SkillRating.Start;
        /// <summary>The sender's player id, as the sender says. Prefer the one the lobby service gives where there is one.</summary>
        public string PlayerId = "";

        public static HelloMessage For(Club c, int rating = SkillRating.Start, string playerId = "") => new HelloMessage
        {
            Name = c.Name, Short = c.Short, Kit = c.Kit, Trim = c.Trim, Shorts = c.Shorts, KeeperKit = c.KeeperKit, Rating = rating, PlayerId = playerId ?? "",
        };

        public byte[] ToBytes()
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms, Encoding.UTF8);
            w.Write((byte)NetMsg.Hello);
            w.Write(Version);
            foreach (string s in new[] { Name, Short, Kit, Trim, Shorts, KeeperKit }) w.Write(s ?? "");
            w.Write(Rating);
            w.Write(PlayerId ?? "");
            w.Flush();
            return ms.ToArray();
        }

        public static HelloMessage FromBytes(byte[] b, int count)
        {
            if (b == null || count < 5 || b[0] != (byte)NetMsg.Hello) return null;
            try
            {
                using var ms = new MemoryStream(b, 1, count - 1, false);
                using var r = new BinaryReader(ms, Encoding.UTF8);
                var h = new HelloMessage { Version = r.ReadInt32() };
                h.Name = r.ReadString();
                h.Short = r.ReadString();
                h.Kit = r.ReadString();
                h.Trim = r.ReadString();
                h.Shorts = r.ReadString();
                h.KeeperKit = r.ReadString();
                h.Rating = SkillRating.Clamp(r.ReadInt32());
                h.PlayerId = PlayerBlocks.Clean(r.ReadString()) ?? "";
                return h;
            }
            catch (Exception e) when (e is EndOfStreamException || e is IOException || e is FormatException || e is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>
        /// The friend's club, made safe to show: names and codes cleaned like a team file's, colours checked,
        /// and the rating set to <paramref name="rating"/> so the match is even.
        /// </summary>
        public Club ToClub(string id, Club fallback, float rating)
        {
            string name = TeamPacks.Name(Name);
            string code = TeamPacks.Code(Short);
            return new Club
            {
                Id = id,
                Name = name ?? fallback.Name,
                Short = code ?? fallback.Short,
                Level = "",
                Kit = TeamPacks.Colour(Kit) ?? fallback.Kit,
                Trim = TeamPacks.Colour(Trim) ?? fallback.Trim,
                Shorts = TeamPacks.Colour(Shorts) ?? fallback.Shorts,
                KeeperKit = TeamPacks.Colour(KeeperKit) ?? fallback.KeeperKit,
                Rating = rating,
            };
        }
    }
}
