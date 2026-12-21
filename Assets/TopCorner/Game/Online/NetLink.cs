using System.Collections.Generic;

namespace TopCorner.Game
{
    /// <summary>A Relay region: its id, and a name to show.</summary>
    public struct RegionInfo
    {
        public string Id;
        public string Name;
    }

    public enum LinkState
    {
        Idle,
        /// <summary>Signing in, asking for a code, or connecting.</summary>
        Working,
        /// <summary>Hosting: the code is ready and nobody has joined yet.</summary>
        Waiting,
        Connected,
        /// <summary>Something went wrong; Error says what, in words for the player.</summary>
        Failed,
        /// <summary>The other phone hung up.</summary>
        Closed,
    }

    /// <summary>
    /// A connection to one friend's phone. One side hosts and gets a short code; the other joins with it.
    /// Messages are byte arrays: reliable ones arrive once and in order, unreliable ones may be lost but
    /// never arrive late out of order.
    /// </summary>
    public interface INetLink
    {
        /// <summary>False when this build has no online services (the switch is off).</summary>
        bool Available { get; }
        LinkState State { get; }
        /// <summary>The friend code, once hosting.</summary>
        string Code { get; }
        string Error { get; }

        /// <summary>True while finding or playing a random opponent rather than a friend.</summary>
        bool Random { get; }
        /// <summary>This phone opened the room, so it runs the match. In a random match the search decides.</summary>
        bool Hosting { get; }

        void Host();
        void Join(string code);
        /// <summary>Finds a stranger near this skill rating who is also looking for a game, or waits for one.</summary>
        /// <summary>again: carry on an earlier search (after turning someone away) without restarting its clock.</summary>
        void FindRandom(int rating, bool again = false);
        /// <summary>While searching: how far from your rating an opponent may be. int.MaxValue for anyone.</summary>
        int SearchWindow { get; }

        /// <summary>The region the player picked, or empty for AUTO. Set it before Host or FindRandom.</summary>
        string ChosenRegion { get; set; }
        /// <summary>The regions on offer, once FetchRegions has finished. Empty until then, or offline.</summary>
        IReadOnlyList<RegionInfo> RegionList { get; }
        /// <summary>The closest region as measured, or null until known.</summary>
        string ClosestRegion { get; }
        /// <summary>While searching: the region the search is limited to, or null for anywhere.</summary>
        string SearchingRegion { get; }
        /// <summary>In a random match, the other player's id as the lobby service reported it; null when unknown (or a friend match).</summary>
        string PeerId { get; }
        /// <summary>Players the search should skip (blocked, or turned away this session). Checked against lobby hosts.</summary>
        System.Func<string, bool> ShouldAvoid { get; set; }
        /// <summary>Asks the service for its regions and measures which is closest. Safe to call more than once.</summary>
        void FetchRegions();
        /// <summary>Call every frame: moves the connection along and collects messages.</summary>
        void Tick();
        void Send(byte[] message, bool reliable);
        /// <summary>The next received message, or null.</summary>
        byte[] Receive();
        void Close();
    }

    /// <summary>The link when online services are switched off.</summary>
    public sealed class OfflineLink : INetLink
    {
        public bool Available => false;
        public LinkState State { get; private set; }
        public string Code => "";
        public string Error { get; private set; } = "";

        public bool Random { get; private set; }
        public bool Hosting => false;

        public void Host()
        {
            Random = false;
            Fail();
        }

        public void Join(string code)
        {
            Random = false;
            Fail();
        }
        public int SearchWindow => int.MaxValue;
        public string ChosenRegion { get; set; } = "";
        public IReadOnlyList<RegionInfo> RegionList { get; } = new List<RegionInfo>();
        public string ClosestRegion => null;
        public string SearchingRegion => null;
        public void FetchRegions() { }
        public string PeerId => null;
        public System.Func<string, bool> ShouldAvoid { get; set; }

        public void FindRandom(int rating, bool again = false)
        {
            Random = true;
            Fail();
        }

        void Fail()
        {
            State = LinkState.Failed;
            Error = "Online play is switched off in this build.";
        }

        public void Tick() { }
        public void Send(byte[] message, bool reliable) { }
        public byte[] Receive() => null;
        public void Close() => State = LinkState.Idle;
    }

    public static class NetLinks
    {
        public static INetLink Create(OnlineSync online)
        {
#if TOPCORNER_ONLINE
            return new RelayLink(online);
#else
            return new OfflineLink();
#endif
        }

        /// <summary>A typed code made comparable: capitals, letters and digits only.</summary>
        public static string CleanCode(string raw)
        {
            if (raw == null) return "";
            var sb = new System.Text.StringBuilder(8);
            foreach (char ch in raw.ToUpperInvariant())
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
            return sb.Length > 12 ? sb.ToString(0, 12) : sb.ToString();
        }
    }
}
