#if TOPCORNER_ONLINE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Qos;
using TopCorner.Core.Online;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// A match connection through Unity Relay. For a friend match, the host asks Relay for a room and gets a short code
    /// and the guest joins with it. For a random match, Unity Lobby pairs two strangers: a player looking for a game
    /// joins an open lobby and reads its Relay code, or opens a room and a lobby of their own and waits.
    /// For both: the host asks Relay for a room and gets a short code,
    /// the guest joins with it, and Unity Transport carries the messages. Neither phone needs an open port.
    /// Compiled only when the TOPCORNER_ONLINE switch is on.
    /// </summary>
    public sealed class RelayLink : INetLink
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // Browsers can't open UDP sockets, so a web build reaches Relay over secure WebSockets.
        const string Protocol = "wss";
#else
        const string Protocol = "dtls";
#endif
        const int TimeoutMs = 10000;
        /// <summary>Only players on the same message version find each other.</summary>
        static readonly string Version = "v" + TopCorner.Core.Online.HelloMessage.Protocol;
        const string VersionKey = "version";
        const string RelayKey = "relay";
        const string RatingKey = "rating";
        const string RegionKey = "region";
        const string AnyRegion = "any";
        const float HeartbeatEvery = 15f;
        const float SearchFor = 180f;
        const int MaxStaleRooms = 3;

        readonly OnlineSync _online;
        readonly Queue<byte[]> _inbox = new Queue<byte[]>();
        NetworkDriver _driver;
        NetworkPipeline _reliable, _unreliable;
        NetworkConnection _peer;
        bool _hosting;
        int _attempt;

        // Random matches.
        bool _random;
        string _lobbyId, _joinedLobbyId;
        float _searchStart, _heartbeatAt, _recheckAt;
        int _staleRooms;
        bool _lobbyBusy;
        readonly System.Random _jitter = new System.Random();

        public RelayLink(OnlineSync online) => _online = online;

        public bool Available => true;
        public LinkState State { get; private set; }
        public string Code { get; private set; } = "";
        public string Error { get; private set; } = "";

        public bool Random => _random;
        public bool Hosting => _hosting;

        public void Host() => _ = HostAsync(++_attempt);

        public void Join(string code) => _ = JoinAsync(NetLinks.CleanCode(code), ++_attempt);

        int _rating = TopCorner.Core.Online.SkillRating.Start;
        string _roomRegion;

        // ------------------------------------------------------------------ regions

        readonly List<RegionInfo> _regions = new List<RegionInfo>();
        string _closest;
        Task _regionsTask;

        public string ChosenRegion { get; set; } = "";
        public IReadOnlyList<RegionInfo> RegionList => _regions;
        public string ClosestRegion => _closest;

        public string SearchingRegion =>
            _random && (State == LinkState.Working || State == LinkState.Waiting)
                ? Regions.SearchRegion(ChosenRegion, _closest, Time.realtimeSinceStartup - _searchStart)
                : null;

        public void FetchRegions()
        {
            if (_regionsTask == null || (_regionsTask.IsCompleted && (_regions.Count == 0 || _closest == null))) _regionsTask = FetchRegionsAsync();
        }

        async Task FetchRegionsAsync()
        {
            try
            {
                await SignIn();
                if (_regions.Count == 0)
                {
                    foreach (Region r in await RelayService.Instance.ListRegionsAsync())
                    {
                        string id = Regions.Clean(r.Id);
                        if (id == Regions.Auto) continue;
                        _regions.Add(new RegionInfo { Id = id, Name = string.IsNullOrWhiteSpace(r.Description) ? id : r.Description.Trim() });
                    }
                }
                if (_closest == null)
                {
                    // Pings each region's Relay servers and sorts them, closest first.
                    IList<IQosAnnotatedResult> results = await QosService.Instance.GetSortedRelayQosResultsAsync(null);
                    if (results != null && results.Count > 0)
                    {
                        string best = Regions.Clean(results[0].Region);
                        if (best != Regions.Auto) _closest = best;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Regions: " + e.Message);
            }
        }

        /// <summary>Waits for the closest region when on AUTO, so the search can stay near home. Gives up quietly.</summary>
        async Task KnowRegion()
        {
            if (!string.IsNullOrEmpty(ChosenRegion) || _closest != null) return;
            FetchRegions();
            Task t = _regionsTask;
            if (await Task.WhenAny(t, Task.Delay(4000)) != t) Debug.LogWarning("Regions: still measuring, searching anywhere");
        }

        /// <summary>A room in the chosen or closest region. If that region is refused, lets the service pick.</summary>
        async Task<Allocation> Allocate()
        {
            string region = Regions.RoomRegion(ChosenRegion, _closest);
            if (region == null) return await RelayService.Instance.CreateAllocationAsync(1);
            try
            {
                return await RelayService.Instance.CreateAllocationAsync(1, region);
            }
            catch (RelayServiceException e)
            {
                Debug.LogWarning("Relay refused region " + region + ": " + e.Message);
                return await RelayService.Instance.CreateAllocationAsync(1);
            }
        }

        public int SearchWindow => TopCorner.Core.Online.SkillRating.Window(Time.realtimeSinceStartup - _searchStart);

        /// <summary>Lobby filters for opponents within the current window of our rating.</summary>
        List<QueryFilter> Filters()
        {
            var f = new List<QueryFilter>
            {
                new QueryFilter(QueryFilter.FieldOptions.S1, Version, QueryFilter.OpOptions.EQ),
                new QueryFilter(QueryFilter.FieldOptions.AvailableSlots, "0", QueryFilter.OpOptions.GT),
            };
            string region = SearchingRegion;
            if (region != null) f.Add(new QueryFilter(QueryFilter.FieldOptions.S2, region, QueryFilter.OpOptions.EQ));
            int window = SearchWindow;
            if (window != int.MaxValue)
            {
                f.Add(new QueryFilter(QueryFilter.FieldOptions.N1, (_rating - window).ToString(), QueryFilter.OpOptions.GE));
                f.Add(new QueryFilter(QueryFilter.FieldOptions.N1, (_rating + window).ToString(), QueryFilter.OpOptions.LE));
            }
            return f;
        }

        public void FindRandom(int rating, bool again = false)
        {
            _rating = TopCorner.Core.Online.SkillRating.Clamp(rating);
            _staleRooms = 0;
            if (!again) _searchStart = Time.realtimeSinceStartup;
            _ = RandomAsync(++_attempt);
        }

        // ------------------------------------------------------------------ random match

        async Task RandomAsync(int attempt)
        {
            Reset();
            _random = true;
            State = LinkState.Working;
            try
            {
                await SignIn();
                await KnowRegion();
                if (attempt != _attempt) return;
                if (await TryJoinOpenLobby(attempt)) return;
                if (attempt != _attempt) return;

                // Nobody is waiting: open a room and wait in a lobby of our own.
                Allocation room = await Allocate();
                _roomRegion = Regions.Clean(room.Region);
                string code = await RelayService.Instance.GetJoinCodeAsync(room.AllocationId);
                if (attempt != _attempt) return;
                RelayServerData data = room.ToRelayServerData(Protocol);
                if (!Start(ref data)) return;
                if (_driver.Bind(NetworkEndpoint.AnyIpv4) != 0 || _driver.Listen() != 0)
                {
                    Fail("Couldn't open a room. Try again.");
                    return;
                }
                _hosting = true;
                Code = code;
                await OpenLobby(attempt);
                if (attempt != _attempt) return;
                State = LinkState.Waiting;
            }
            catch (Exception e)
            {
                if (attempt == _attempt) Fail("Couldn't get online. Check your connection.", e);
            }
        }

        /// <summary>Joins someone's open lobby and connects to their room. False when nobody is waiting.</summary>
        async Task<bool> TryJoinOpenLobby(int attempt)
        {
            Lobby lobby;
            try
            {
                lobby = await LobbyService.Instance.QuickJoinLobbyAsync(new QuickJoinLobbyOptions { Filter = Filters() });
            }
            catch (LobbyServiceException e) when (e.Reason == LobbyExceptionReason.NoOpenLobbies || e.Reason == LobbyExceptionReason.LobbyNotFound || e.Reason == LobbyExceptionReason.LobbyConflict)
            {
                return false;
            }
            if (lobby == null) return false;
            return await ConnectToLobby(lobby, attempt);
        }

        /// <summary>Connects to the room of a lobby we just joined. False when the room was gone.</summary>
        async Task<bool> ConnectToLobby(Lobby lobby, int attempt)
        {
            _joinedLobbyId = lobby.Id;
            if (ShouldAvoid != null && ShouldAvoid(lobby.HostId))
            {
                // Someone this player blocked (or turned away): leave, and wait for someone else instead.
                LeaveJoinedLobby();
                return false;
            }
            PeerId = PlayerBlocks.Clean(lobby.HostId);
            if (attempt != _attempt)
            {
                LeaveJoinedLobby();
                return true;
            }
            string code = lobby.Data != null && lobby.Data.TryGetValue(RelayKey, out DataObject d) ? d.Value : null;
            try
            {
                if (string.IsNullOrEmpty(code)) throw new InvalidOperationException("lobby without a room");
                JoinAllocation room = await RelayService.Instance.JoinAllocationAsync(code);
                if (attempt != _attempt) return true;
                RelayServerData data = room.ToRelayServerData(Protocol);
                if (!Start(ref data)) return true;
                _hosting = false;
                _peer = _driver.Connect(data.Endpoint);
                Code = code;
                return true; // Tick reports the connection, or tries again if the room was stale
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                // The host left without closing the lobby. Leave it and keep looking.
                Debug.LogWarning("Random match: stale room: " + e.Message);
                LeaveJoinedLobby();
                return false;
            }
        }

        async Task OpenLobby(int attempt)
        {
            Lobby lobby = await LobbyService.Instance.CreateLobbyAsync("match", 2, new CreateLobbyOptions
            {
                IsPrivate = false,
                Data = new Dictionary<string, DataObject>
                {
                    [VersionKey] = new DataObject(DataObject.VisibilityOptions.Public, Version, DataObject.IndexOptions.S1),
                    [RelayKey] = new DataObject(DataObject.VisibilityOptions.Member, Code),
                    [RatingKey] = new DataObject(DataObject.VisibilityOptions.Public, _rating.ToString(), DataObject.IndexOptions.N1),
                    [RegionKey] = new DataObject(DataObject.VisibilityOptions.Public, string.IsNullOrEmpty(_roomRegion) ? AnyRegion : _roomRegion, DataObject.IndexOptions.S2),
                },
            });
            _lobbyId = lobby.Id;
            if (attempt != _attempt)
            {
                CloseLobby();
                return;
            }
            float now = Time.realtimeSinceStartup;
            _heartbeatAt = now + HeartbeatEvery;
            _recheckAt = now + 8f + (float)_jitter.NextDouble() * 8f;
        }

        /// <summary>While waiting: keep the lobby alive, and now and then look again in case someone else opened one at the same moment.</summary>
        void TickRandom()
        {
            if (!_random || State != LinkState.Waiting || _lobbyBusy) return;
            float now = Time.realtimeSinceStartup;
            if (now - _searchStart > SearchFor)
            {
                Fail("Nobody's looking for a game right now. Try again soon, or play a friend.");
                return;
            }
            if (_lobbyId != null && now >= _heartbeatAt)
            {
                _heartbeatAt = now + HeartbeatEvery;
                _ = Quietly(LobbyService.Instance.SendHeartbeatPingAsync(_lobbyId));
            }
            if (now >= _recheckAt)
            {
                _recheckAt = now + 10f + (float)_jitter.NextDouble() * 8f;
                _ = Recheck(_attempt);
            }
        }

        async Task Recheck(int attempt)
        {
            _lobbyBusy = true;
            try
            {
                // Close our lobby first so the other player can't join us while we join them.
                string mine = _lobbyId;
                _lobbyId = null;
                if (mine != null) await LobbyService.Instance.DeleteLobbyAsync(mine);
                if (attempt != _attempt || State != LinkState.Waiting) return;
                Lobby lobby;
                try
                {
                    lobby = await LobbyService.Instance.QuickJoinLobbyAsync(new QuickJoinLobbyOptions { Filter = Filters() });
                }
                catch (LobbyServiceException e) when (e.Reason == LobbyExceptionReason.NoOpenLobbies || e.Reason == LobbyExceptionReason.LobbyNotFound || e.Reason == LobbyExceptionReason.LobbyConflict)
                {
                    lobby = null;
                }
                if (attempt != _attempt || State != LinkState.Waiting)
                {
                    if (lobby != null) _ = Quietly(LobbyService.Instance.RemovePlayerAsync(lobby.Id, AuthenticationService.Instance.PlayerId));
                    return;
                }
                if (lobby != null)
                {
                    // Someone else is waiting: drop our room and join theirs.
                    int next = ++_attempt;
                    Reset();
                    _random = true;
                    State = LinkState.Working;
                    if (!await ConnectToLobby(lobby, next) && next == _attempt) _ = RandomAsync(++_attempt);
                    return;
                }
                await OpenLobby(attempt);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Random match: recheck: " + e.Message);
                if (attempt == _attempt && _lobbyId == null && State == LinkState.Waiting)
                {
                    try { await OpenLobby(attempt); }
                    catch (Exception e2) { if (attempt == _attempt) Fail("Couldn't get online. Check your connection.", e2); }
                }
            }
            finally
            {
                _lobbyBusy = false;
            }
        }

        public string PeerId { get; private set; }
        public Func<string, bool> ShouldAvoid { get; set; }

        /// <summary>The host learns who joined from the lobby service (not from what they say), then closes the lobby.</summary>
        async Task IdentifyThenCloseLobby(string lobbyId, int attempt)
        {
            _lobbyId = null;
            try
            {
                Lobby lobby = await LobbyService.Instance.GetLobbyAsync(lobbyId);
                string me = AuthenticationService.Instance.PlayerId;
                if (attempt == _attempt && lobby?.Players != null)
                    foreach (Player p in lobby.Players)
                        if (p.Id != me) PeerId = PlayerBlocks.Clean(p.Id);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Random match: couldn't read the lobby: " + e.Message);
            }
            await Quietly(LobbyService.Instance.DeleteLobbyAsync(lobbyId));
        }

        void CloseLobby()
        {
            if (_lobbyId == null) return;
            _ = Quietly(LobbyService.Instance.DeleteLobbyAsync(_lobbyId));
            _lobbyId = null;
        }

        void LeaveJoinedLobby()
        {
            if (_joinedLobbyId == null) return;
            string id = _joinedLobbyId;
            _joinedLobbyId = null;
            try { _ = Quietly(LobbyService.Instance.RemovePlayerAsync(id, AuthenticationService.Instance.PlayerId)); }
            catch (Exception) { }
        }

        static async Task Quietly(Task t)
        {
            try { await t; }
            catch (Exception e) { Debug.LogWarning("Random match: " + e.Message); }
        }

        // ------------------------------------------------------------------ friend match

        async Task HostAsync(int attempt)
        {
            Reset();
            State = LinkState.Working;
            try
            {
                await SignIn();
                await KnowRegion();
                Allocation room = await Allocate();
                string code = await RelayService.Instance.GetJoinCodeAsync(room.AllocationId);
                if (attempt != _attempt) return;
                RelayServerData data = room.ToRelayServerData(Protocol);
                if (!Start(ref data)) return;
                if (_driver.Bind(NetworkEndpoint.AnyIpv4) != 0 || _driver.Listen() != 0)
                {
                    Fail("Couldn't open the room. Try again.");
                    return;
                }
                _hosting = true;
                Code = code;
                State = LinkState.Waiting;
            }
            catch (RelayServiceException e)
            {
                if (attempt == _attempt) Fail("Couldn't make a code right now. Try again in a moment.", e);
            }
            catch (Exception e)
            {
                if (attempt == _attempt) Fail("Couldn't get online. Check your connection.", e);
            }
        }

        async Task JoinAsync(string code, int attempt)
        {
            Reset();
            if (code.Length < 4)
            {
                Fail("Type the code your friend sees.");
                return;
            }
            State = LinkState.Working;
            try
            {
                await SignIn();
                JoinAllocation room = await RelayService.Instance.JoinAllocationAsync(code);
                if (attempt != _attempt) return;
                RelayServerData data = room.ToRelayServerData(Protocol);
                if (!Start(ref data)) return;
                _hosting = false;
                _peer = _driver.Connect(data.Endpoint);
                Code = code;
            }
            catch (RelayServiceException e) when (e.Reason == RelayExceptionReason.JoinCodeNotFound || e.Reason == RelayExceptionReason.InvalidArgument || e.Reason == RelayExceptionReason.InvalidRequest)
            {
                if (attempt == _attempt) Fail("That code didn't work. Check it with your friend.", e);
            }
            catch (RelayServiceException e)
            {
                if (attempt == _attempt) Fail("Couldn't join right now. Try again in a moment.", e);
            }
            catch (Exception e)
            {
                if (attempt == _attempt) Fail("Couldn't get online. Check your connection.", e);
            }
        }

        async Task SignIn()
        {
            await _online.Backend.SignInAsync();
            if (!_online.Backend.SignedIn) throw new InvalidOperationException("not signed in");
        }

        bool Start(ref RelayServerData data)
        {
            var settings = new NetworkSettings(Allocator.Temp);
            settings.WithRelayParameters(ref data);
            settings.WithNetworkConfigParameters(connectTimeoutMS: 1000, maxConnectAttempts: 10, disconnectTimeoutMS: TimeoutMs);
#if UNITY_WEBGL && !UNITY_EDITOR
            _driver = NetworkDriver.Create(new WebSocketNetworkInterface(), settings);
#else
            _driver = NetworkDriver.Create(settings);
#endif
            settings.Dispose();
            if (!_driver.IsCreated)
            {
                Fail("Couldn't start the connection.");
                return false;
            }
            _reliable = _driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            _unreliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(UnreliableSequencedPipelineStage));
            return true;
        }

        public void Tick()
        {
            TickRandom();
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();

            if (_hosting)
            {
                NetworkConnection c;
                while ((c = _driver.Accept()) != default)
                {
                    if (_peer.IsCreated) _driver.Disconnect(c); // the room is for two
                    else
                    {
                        _peer = c;
                        State = LinkState.Connected;
                        if (_random && _lobbyId != null) _ = IdentifyThenCloseLobby(_lobbyId, _attempt);
                        else CloseLobby(); // matched: nobody else should find this room
                    }
                }
            }

            NetworkEvent.Type type;
            while ((type = _driver.PopEvent(out NetworkConnection from, out DataStreamReader reader)) != NetworkEvent.Type.Empty)
            {
                if (from != _peer) continue;
                switch (type)
                {
                    case NetworkEvent.Type.Connect:
                        State = LinkState.Connected;
                        // In a random match, stay in the lobby so the host can read who joined; it deletes the lobby next.
                        if (!_random) LeaveJoinedLobby();
                        break;
                    case NetworkEvent.Type.Data:
                        var bytes = new byte[reader.Length];
                        reader.ReadBytes(new Span<byte>(bytes));
                        _inbox.Enqueue(bytes);
                        break;
                    case NetworkEvent.Type.Disconnect:
                        _peer = default;
                        if (State == LinkState.Connected) State = LinkState.Closed;
                        else if (_random && !_hosting && ++_staleRooms <= MaxStaleRooms)
                        {
                            // That room was gone. Keep looking.
                            LeaveJoinedLobby();
                            _ = RandomAsync(++_attempt);
                            return;
                        }
                        else Fail(_hosting ? "Your friend couldn't connect." : "Couldn't reach your friend. Try a new code.");
                        break;
                }
            }
        }

        public void Send(byte[] message, bool reliable)
        {
            if (State != LinkState.Connected || !_driver.IsCreated || !_peer.IsCreated || message == null) return;
            if (_driver.BeginSend(reliable ? _reliable : _unreliable, _peer, out DataStreamWriter writer) != 0) return;
            if (!writer.WriteBytes(new Span<byte>(message)))
            {
                _driver.AbortSend(writer);
                return;
            }
            _driver.EndSend(writer);
        }

        public byte[] Receive() => _inbox.Count > 0 ? _inbox.Dequeue() : null;

        public void Close()
        {
            _attempt++;
            Reset();
            State = LinkState.Idle;
        }

        void Reset()
        {
            CloseLobby();
            LeaveJoinedLobby();
            _random = false;
            PeerId = null;
            if (_driver.IsCreated)
            {
                if (_peer.IsCreated)
                {
                    _driver.Disconnect(_peer);
                    _driver.ScheduleUpdate().Complete(); // let the goodbye out
                }
                _driver.Dispose();
            }
            _driver = default;
            _peer = default;
            _hosting = false;
            _inbox.Clear();
            Code = "";
            Error = "";
        }

        void Fail(string message, Exception e = null)
        {
            if (e != null) Debug.LogWarning("Friend match: " + e.Message);
            Reset();
            Error = message;
            State = LinkState.Failed;
        }
    }
}
#endif
