#if TOPCORNER_ONLINE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// A friend match connection through Unity Relay: the host asks Relay for a room and gets a short code,
    /// the guest joins with it, and Unity Transport carries the messages. Neither phone needs an open port.
    /// Compiled only when the TOPCORNER_ONLINE switch is on.
    /// </summary>
    public sealed class RelayLink : INetLink
    {
        const string Protocol = "dtls";
        const int TimeoutMs = 10000;

        readonly OnlineSync _online;
        readonly Queue<byte[]> _inbox = new Queue<byte[]>();
        NetworkDriver _driver;
        NetworkPipeline _reliable, _unreliable;
        NetworkConnection _peer;
        bool _hosting;
        int _attempt;

        public RelayLink(OnlineSync online) => _online = online;

        public bool Available => true;
        public LinkState State { get; private set; }
        public string Code { get; private set; } = "";
        public string Error { get; private set; } = "";

        public void Host() => _ = HostAsync(++_attempt);

        public void Join(string code) => _ = JoinAsync(NetLinks.CleanCode(code), ++_attempt);

        async Task HostAsync(int attempt)
        {
            Reset();
            State = LinkState.Working;
            try
            {
                await SignIn();
                Allocation room = await RelayService.Instance.CreateAllocationAsync(1);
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
            _driver = NetworkDriver.Create(settings);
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
                        break;
                    case NetworkEvent.Type.Data:
                        var bytes = new byte[reader.Length];
                        reader.ReadBytes(new Span<byte>(bytes));
                        _inbox.Enqueue(bytes);
                        break;
                    case NetworkEvent.Type.Disconnect:
                        _peer = default;
                        if (State == LinkState.Connected) State = LinkState.Closed;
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
