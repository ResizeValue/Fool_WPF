using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Fool_WPF.Net
{
    /// <summary>
    /// The lobby host. Accepts peers, keeps the seat list, and later relays game snapshots.
    ///
    /// Host-authoritative on purpose: only this side runs the rules, so there is no shared
    /// simulation to desync and no client can see a hand it should not. Events are raised on
    /// background threads - the UI marshals them.
    /// </summary>
    class Game_Host : IDisposable
    {
        public event Action<string> Peer_Joined;
        public event Action<string> Peer_Left;
        public event Action Roster_Changed;
        public event Action<int, Net_Message> Input_Received;   // seat, message

        readonly TcpListener listener;
        readonly CancellationTokenSource cts = new CancellationTokenSource();
        readonly List<Peer> peers = new List<Peer>();
        readonly object gate = new object();

        UdpClient beacon;

        public string HostName { get; }
        public Game_Setup Setup { get; private set; }
        public int Port { get; }

        /// <summary>Router forwarding, so the lobby is reachable from outside the LAN.</summary>
        public Port_Mapper Mapper { get; private set; }

        /// <summary>Raised once the reachability check finishes. Fires on a background thread.</summary>
        public event Action Reach_Known;

        class Peer
        {
            public TcpClient Tcp;
            public NetworkStream Stream;
            public string Name;
            public int Seat = -1;
            public bool Alive = true;
        }

        public Game_Host(string hostName, Game_Setup setup, int port = Net_Protocol.GamePort)
        {
            HostName = String.IsNullOrWhiteSpace(hostName) ? "HOST" : hostName.Trim();
            Setup = setup;
            Port = port;
            listener = new TcpListener(IPAddress.Any, port);
        }

        public void Start()
        {
            listener.Start();
            _ = Task.Run(Accept_Loop);
            _ = Task.Run(Beacon_Loop);

            // Ask the router to forward the port so people off the LAN can join. Runs in the
            // background - the lobby is usable immediately either way.
            Mapper = new Port_Mapper(Port, Local_Address());
            _ = Task.Run(async () =>
            {
                await Mapper.Open();
                Reach_Known?.Invoke();
            });
        }

        /// <summary>Seat names in seat order; seat 0 is always the host.</summary>
        public List<string> Roster()
        {
            lock (gate)
            {
                List<string> names = new List<string> { HostName };
                names.AddRange(peers.Where(p => p.Alive).Select(p => p.Name));
                while (names.Count < Setup.PlayerCount) names.Add("BOT");
                return names.Take(Setup.PlayerCount).ToList();
            }
        }

        public int HumanCount
        {
            get { lock (gate) return 1 + peers.Count(p => p.Alive); }
        }

        public void Update_Setup(Game_Setup setup)
        {
            Setup = setup;
            Assign_Seats();
            Broadcast_Lobby();
        }

        void Assign_Seats()
        {
            lock (gate)
            {
                int seat = 1;
                foreach (Peer p in peers.Where(p => p.Alive))
                    p.Seat = seat < Setup.PlayerCount ? seat++ : -1;   // -1 = no room, spectating
            }
        }

        async Task Accept_Loop()
        {
            while (!cts.IsCancellationRequested)
            {
                TcpClient tcp;
                try { tcp = await listener.AcceptTcpClientAsync(cts.Token); }
                catch (OperationCanceledException) { return; }
                catch (SocketException) { return; }
                catch (ObjectDisposedException) { return; }

                tcp.NoDelay = true;
                Peer peer = new Peer { Tcp = tcp, Stream = tcp.GetStream(), Name = "PLAYER" };
                lock (gate) peers.Add(peer);
                _ = Task.Run(() => Peer_Loop(peer));
            }
        }

        async Task Peer_Loop(Peer peer)
        {
            try
            {
                while (!cts.IsCancellationRequested)
                {
                    Net_Message m = await Net_Protocol.ReadAsync(peer.Stream, cts.Token);
                    if (m == null) break;

                    if (m.Kind == Net_Kind.Hello)
                    {
                        peer.Name = String.IsNullOrWhiteSpace(m.Name) ? "PLAYER" : m.Name.Trim().ToUpperInvariant();
                        Assign_Seats();
                        Peer_Joined?.Invoke(peer.Name);
                        Roster_Changed?.Invoke();
                        Broadcast_Lobby();
                    }
                    else if (m.Kind == Net_Kind.Input)
                    {
                        if (peer.Seat >= 0) Input_Received?.Invoke(peer.Seat, m);
                    }
                }
            }
            catch (Exception) { /* peer dropped; handled below */ }

            peer.Alive = false;
            lock (gate) peers.Remove(peer);
            try { peer.Tcp.Close(); } catch (Exception) { }

            Assign_Seats();
            Peer_Left?.Invoke(peer.Name);
            Roster_Changed?.Invoke();
            Broadcast_Lobby();
        }

        public void Broadcast_Lobby()
        {
            List<string> roster = Roster();
            lock (gate)
            {
                foreach (Peer p in peers.Where(p => p.Alive).ToList())
                {
                    Lobby_Dto dto = new Lobby_Dto
                    {
                        HostName = HostName,
                        Players = roster.ToArray(),
                        IsBot = roster.Select((n, i) => i >= HumanCount).ToArray(),
                        DeckSize = Setup.DeckSize,
                        PlayerCount = Setup.PlayerCount,
                        Difficulty = (int)Setup.Level,
                        YourSeat = p.Seat
                    };
                    Send(p, new Net_Message { Kind = Net_Kind.Lobby, Lobby = dto });
                }
            }
        }

        public void Broadcast_Start()
        {
            lock (gate)
                foreach (Peer p in peers.Where(p => p.Alive).ToList())
                    Send(p, new Net_Message { Kind = Net_Kind.Start });
        }

        /// <summary>Push a snapshot built specifically for one seat.</summary>
        public void Send_State(int seat, Snapshot_Dto state)
        {
            lock (gate)
            {
                Peer p = peers.FirstOrDefault(x => x.Alive && x.Seat == seat);
                if (p != null) Send(p, new Net_Message { Kind = Net_Kind.State, State = state });
            }
        }

        public IEnumerable<int> Remote_Seats()
        {
            lock (gate) return peers.Where(p => p.Alive && p.Seat >= 0).Select(p => p.Seat).ToList();
        }

        void Send(Peer p, Net_Message m)
        {
            try
            {
                byte[] frame = Net_Protocol.Encode(m);
                p.Stream.Write(frame, 0, frame.Length);
            }
            catch (Exception) { p.Alive = false; }
        }

        /// <summary>Answer LAN discovery pings so peers can find this lobby without an IP.</summary>
        async Task Beacon_Loop()
        {
            try
            {
                beacon = new UdpClient(Net_Protocol.DiscoveryPort);
                beacon.EnableBroadcast = true;
            }
            catch (SocketException) { return; }   // another lobby already listening here

            while (!cts.IsCancellationRequested)
            {
                UdpReceiveResult res;
                try { res = await beacon.ReceiveAsync(cts.Token); }
                catch (Exception) { return; }

                string text = Encoding.UTF8.GetString(res.Buffer);
                if (!text.StartsWith(Net_Protocol.DiscoveryPing, StringComparison.Ordinal)) continue;

                string reply = String.Format("{0}|{1}|{2}|{3}|{4}",
                    Net_Protocol.DiscoveryPing, HostName, HumanCount, Setup.PlayerCount, Port);
                byte[] bytes = Encoding.UTF8.GetBytes(reply);
                try { await beacon.SendAsync(bytes, bytes.Length, res.RemoteEndPoint); }
                catch (Exception) { }
            }
        }

        public static string Local_Address()
        {
            try
            {
                using Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                s.Connect("8.8.8.8", 65530);          // no traffic - just picks the outbound NIC
                return (s.LocalEndPoint as IPEndPoint)?.Address.ToString() ?? "127.0.0.1";
            }
            catch (SocketException) { return "127.0.0.1"; }
        }

        public void Dispose()
        {
            cts.Cancel();
            lock (gate)
            {
                foreach (Peer p in peers)
                {
                    try { Send(p, new Net_Message { Kind = Net_Kind.Closed, Text = "Host closed the lobby" }); } catch (Exception) { }
                    try { p.Tcp.Close(); } catch (Exception) { }
                }
                peers.Clear();
            }
            try { listener.Stop(); } catch (Exception) { }
            try { beacon?.Dispose(); } catch (Exception) { }
            try { Mapper?.Dispose(); } catch (Exception) { }   // close the hole on the router
            cts.Dispose();
        }
    }
}
