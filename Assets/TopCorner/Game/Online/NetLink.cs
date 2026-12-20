namespace TopCorner.Game
{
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

        void Host();
        void Join(string code);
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

        public void Host() => Fail();
        public void Join(string code) => Fail();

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
