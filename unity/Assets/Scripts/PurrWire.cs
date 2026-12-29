using System;
using System.Collections.Generic;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// The room's link through PurrNet's relay. Everything goes through the relay, never straight between players, so nobody's address is shown to the
    /// others. Each room gets a new transport, which goes when the room closes.
    /// </summary>
    public sealed class PurrWire : IWire
    {
        public event Action Opened;
        public event Action<WireProblem> Failed;
        public event Action<int> Came, Went;
        public event Action<int, byte[]> Got;

        private readonly Queue<Action> _news = new Queue<Action>(); // told once PurrNet has finished its own work, since it may lead to closing it
        private PurrTransport _link;
        private bool _hosting, _open;

        public void Host(string room)
        {
            Make(room, true);
            _link.Listen(0);
        }

        public void Join(string room)
        {
            Make(room, false);
            _link.Connect("", 0);
        }

        private void Make(string room, bool hosting)
        {
            Close();
            NetworkManager.CallAllRegisters(); // PurrNet can't write its own messages without it
            _hosting = hosting;
            var thing = new GameObject("Online Room");
            UnityEngine.Object.DontDestroyOnLoad(thing);
            var link = _link = thing.AddComponent<PurrTransport>();
            link.roomName = room;
            link.attemptDirectConnection = false;
            link.onConnected += (peer, asServer) => { if (hosting && asServer) Tell(link, () => Came?.Invoke(peer.connectionId)); };
            link.onDisconnected += (peer, why, asServer) => { if (hosting && asServer) Tell(link, () => Went?.Invoke(peer.connectionId)); };
            link.onDataReceived += (peer, data, asServer) =>
            {
                if (asServer != hosting || data.length > Message.MostBytes) return;
                var bytes = data.span.ToArray(); // PurrNet uses its own again
                Tell(link, () => Got?.Invoke(hosting ? peer.connectionId : 0, bytes));
            };
        }

        private void Tell(PurrTransport link, Action news) => _news.Enqueue(() => { if (link == _link) news(); });

        public void Send(int to, byte[] bytes, bool canBeLost)
        {
            if (!_open) return;
            var data = new ByteData(bytes, 0, bytes.Length);
            var channel = canBeLost ? Channel.Unreliable : Channel.ReliableOrdered;
            if (_hosting) _link.SendToClient(new Connection(to), data, channel);
            else _link.SendToServer(data, channel);
        }

        public void Kick(int peer)
        {
            if (_open && _hosting) _link.CloseConnection(new Connection(peer));
        }

        public void Close()
        {
            _open = false;
            _news.Clear();
            if (!_link) return;
            var link = _link;
            _link = null;
            link.StopListening();
            link.Disconnect();
            UnityEngine.Object.Destroy(link.gameObject);
        }

        public void Step()
        {
            if (!_link) return;
            float dt = Time.unscaledDeltaTime;
            _link.UnityUpdate(dt);
            _link.SendMessages(dt);
            var state = _hosting ? _link.listenerState : _link.clientState;
            if (!_open && state == ConnectionState.Connected)
            {
                _open = true;
                Opened?.Invoke();
            }
            while (_news.Count > 0) _news.Dequeue()();
            if (!_link || state != ConnectionState.Disconnected) return;
            // PurrNet logs what went wrong but doesn't say. A room that isn't there is by far the likeliest while there's internet.
            var why = _open ? WireProblem.Lost : Application.internetReachability == NetworkReachability.NotReachable ? WireProblem.Unreachable : _hosting ? WireProblem.Taken : WireProblem.NoRoom;
            Close();
            Failed?.Invoke(why);
        }
    }
}
