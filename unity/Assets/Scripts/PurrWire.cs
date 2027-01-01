using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;
using UnityEngine.Networking;

namespace FootRace
{
    /// <summary>
    /// The room's link, by PurrNet. Its relay introduces each guest to the host and they then talk straight to each other, which is quicker. That shows the
    /// host and that guest each other's internet address. Where it can't be done, that guest goes through the relay. Each room gets a new transport, which
    /// goes when the room closes.
    /// </summary>
    public sealed class PurrWire : IWire
    {
        public event Action Opened;
        public event Action<WireProblem> Failed;
        public event Action<int> Came, Went;
        public event Action<int, byte[]> Got;

        private readonly Queue<Action> _news = new Queue<Action>(); // told once PurrNet has finished its own work, since it may lead to closing it
        private PurrTransport _link;
        private bool _hosting, _open, _tried;
        private WireProblem? _problem;

        public void Host(string room)
        {
            Make(room, true);
            Listen(_link);
        }

        private const float DirectWait = 5; // seconds a guest tries to reach the host directly before settling for the relay. Well inside Room.JoinWait
        private const int Rounds = 3;
        private const float MeasureWait = 4; // seconds, and then PurrNet may choose
        private static readonly Dictionary<string, (float Ms, RelayServer Server)> Relays = new Dictionary<string, (float, RelayServer)>(); // the quickest each has answered since the game started

        /// <summary>
        /// Opens the room on the nearest relay. PurrNet takes the first to answer one quick try, so a hiccup just then could put a whole match on the other
        /// side of an ocean. This tries each a few times and goes by its best.
        /// </summary>
        private async void Listen(PurrTransport link)
        {
            Prepare();
            await Task.WhenAny(_measuring, Task.Delay(TimeSpan.FromSeconds(MeasureWait)));
            if (link != _link) return; // they gave up
            RelayServer? nearest = null;
            float best = float.MaxValue;
            foreach (var (ms, server) in Relays.Values)
                if (ms < best) (best, nearest) = (ms, server);
            if (nearest is RelayServer found) link.SetServer(found);
            link.Listen(0);
            _tried = true;
        }

        private static Task _measuring;

        /// <summary>Call when they look like going online: finding the nearest relay takes a few seconds, and then they don't have to wait for it.</summary>
        public static void Prepare()
        {
            if (_measuring != null && !(_measuring.IsCompleted && Relays.Count == 0)) return;
            var asked = new GameObject("Relay Settings");
            asked.SetActive(false);
            _measuring = Measure(asked.AddComponent<PurrTransport>().masterServer);
            UnityEngine.Object.Destroy(asked);
        }

        private static async Task Measure(string master)
        {
            for (int i = 0; i < Rounds; i++)
            {
                try
                {
                    foreach (var m in await PurrTransportUtils.MeasureRelayServersAsync(master))
                        if (m.error == null && (!Relays.TryGetValue(m.server.region, out var was) || m.milliseconds < was.Ms)) Relays[m.server.region] = (m.milliseconds, m.server);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Couldn't measure the relays: " + e.Message); // PurrNet tries for itself, and says if there's no internet
                    return;
                }
            }
        }

        public void Join(string room)
        {
            Make(room, false);
            Ask(room);
        }

        /// <summary>
        /// Asks the relay if there's such a room before joining it, the way PurrNet does. PurrNet asks ten times over ten seconds, then only logs an error,
        /// so a wrong code and no internet would look the same.
        /// </summary>
        private void Ask(string room)
        {
            var link = _link;
            var question = UnityWebRequest.Get(link.masterServer.TrimEnd('/') + "/join");
            question.SetRequestHeader("name", room);
            question.SetRequestHeader("Cache-Control", "no-cache");
            if (link.hasProjectKey) question.SetRequestHeader("project_key", link.projectKey.Trim());
            question.timeout = 10;
            question.SendWebRequest().completed += _ =>
            {
                var result = question.result;
                string answer = question.downloadHandler?.text ?? "";
                question.Dispose();
                if (link != _link) return; // they gave up
                if (result == UnityWebRequest.Result.ConnectionError) _problem = WireProblem.Unreachable;
                else if (result != UnityWebRequest.Result.Success && answer.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0) _problem = WireProblem.NoRoom;
                else
                {
                    link.Connect("", 0);
                    _tried = true;
                }
            };
        }

        private void Make(string room, bool hosting)
        {
            Close();
            NetworkManager.CallAllRegisters(); // PurrNet can't write its own messages without it
            _hosting = hosting;
            var thing = new GameObject("Online Room");
            UnityEngine.Object.DontDestroyOnLoad(thing);
            thing.SetActive(false); // it reads its settings as it wakes
            var link = _link = thing.AddComponent<PurrTransport>();
            // It hangs up after 5 s of silence, which a bad connection can have and come back from. Room decides who has gone. There's no other way to set these.
            JsonUtility.FromJsonOverwrite(FormattableString.Invariant($"{{\"_timeoutInSeconds\":{Room.Silence},\"_natResolveTimeout\":{DirectWait}}}"), link);
            thing.SetActive(true);
            link.roomName = room;
            link.attemptDirectConnection = true;
            link.onConnected += (peer, asServer) => { if (hosting && asServer) Tell(link, () => Came?.Invoke(peer.connectionId)); };
            link.onDisconnected += (peer, why, asServer) => { if (hosting && asServer) Tell(link, () => Went?.Invoke(peer.connectionId)); };
            link.onDataReceived += (peer, data, asServer) =>
            {
                if (asServer != hosting || data.length > Message.MostBytes + Link.Extra) return;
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
            _open = _tried = false;
            _problem = null;
            _news.Clear();
            if (!_link) return;
            var link = _link;
            _link = null;
            link.StopListening();
            link.Disconnect();
            UnityEngine.Object.Destroy(link.gameObject);
        }

        public void Flush()
        {
            if (_link) _link.SendMessages(0); // no more time has gone by since Step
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
                if (!_hosting) Debug.Log(_link.clientSessionLink == PurrTransport.SessionLink.P2P ? "Online: connected straight to the host" : "Online: connected through the relay");
                Opened?.Invoke();
            }
            while (_news.Count > 0) _news.Dequeue()();
            if (!_link || _problem == null && !(_tried && state == ConnectionState.Disconnected)) return;
            // PurrNet logs what went wrong with hosting but doesn't say. Room, which tries another code, gives up after a few.
            var why = _problem ?? (_open ? WireProblem.Lost : _hosting && Application.internetReachability != NetworkReachability.NotReachable ? WireProblem.Taken : WireProblem.Unreachable);
            Close();
            Failed?.Invoke(why);
        }
    }
}
