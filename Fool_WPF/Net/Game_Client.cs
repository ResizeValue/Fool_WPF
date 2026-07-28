using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Fool_WPF.Net
{
    /// <summary>A lobby seen over the network, either discovered or typed in by hand.</summary>
    class Found_Lobby
    {
        public string Host;
        public string Address;
        public int Port;
        public int Players;
        public int Seats;

        public override string ToString() => Host + "  " + Players + "/" + Seats;
    }

    /// <summary>
    /// The joining side. Sends intents, receives lobby rosters and personalised game snapshots.
    /// Events fire on background threads; the UI marshals them.
    /// </summary>
    class Game_Client : IDisposable
    {
        public event Action<Lobby_Dto> Lobby_Updated;
        public event Action Game_Started;
        public event Action<Snapshot_Dto> State_Received;
        public event Action<string> Disconnected;

        TcpClient tcp;
        NetworkStream stream;
        readonly CancellationTokenSource cts = new CancellationTokenSource();

        public string Name { get; }
        public int Seat { get; private set; } = -1;
        public bool Connected => tcp != null && tcp.Connected;

        public Game_Client(string name)
        {
            Name = String.IsNullOrWhiteSpace(name) ? "PLAYER" : name.Trim().ToUpperInvariant();
        }

        public async Task<string> Connect(string address, int port)
        {
            try
            {
                tcp = new TcpClient { NoDelay = true };
                Task connect = tcp.ConnectAsync(address, port);
                Task done = await Task.WhenAny(connect, Task.Delay(5000));
                if (done != connect || !tcp.Connected) return "Could not reach " + address + ":" + port;

                stream = tcp.GetStream();
                Send(new Net_Message { Kind = Net_Kind.Hello, Name = Name });
                _ = Task.Run(Receive_Loop);
                return null;
            }
            catch (SocketException e) { return e.SocketErrorCode.ToString(); }
            catch (Exception e) { return e.Message; }
        }

        async Task Receive_Loop()
        {
            string why = "Connection lost";
            try
            {
                while (!cts.IsCancellationRequested)
                {
                    Net_Message m = await Net_Protocol.ReadAsync(stream, cts.Token);
                    if (m == null) break;

                    switch (m.Kind)
                    {
                        case Net_Kind.Lobby:
                            if (m.Lobby != null) Seat = m.Lobby.YourSeat;
                            Lobby_Updated?.Invoke(m.Lobby);
                            break;
                        case Net_Kind.Start:
                            Game_Started?.Invoke();
                            break;
                        case Net_Kind.State:
                            if (m.State != null) State_Received?.Invoke(m.State);
                            break;
                        case Net_Kind.Closed:
                            why = m.Text ?? "Host closed the lobby";
                            goto done;
                    }
                }
            }
            catch (Exception) { }
        done:
            Disconnected?.Invoke(why);
        }

        // Cards are named by rank+suit, not by position in the hand - see Cards_From.
        public void Send_Attack(int[] cardKeys) =>
            Send(new Net_Message { Kind = Net_Kind.Input, Act = Net_Act.Attack, Cards = cardKeys });

        public void Send_Beat(int attackIndex, int cardKey) =>
            Send(new Net_Message
            {
                Kind = Net_Kind.Input,
                Act = Net_Act.Beat,
                AttackIndex = attackIndex,
                Cards = new[] { cardKey }
            });

        public void Send_Take() => Send(new Net_Message { Kind = Net_Kind.Input, Act = Net_Act.Take });
        public void Send_Done() => Send(new Net_Message { Kind = Net_Kind.Input, Act = Net_Act.Done });

        void Send(Net_Message m)
        {
            try
            {
                if (stream == null) return;
                byte[] frame = Net_Protocol.Encode(m);
                stream.Write(frame, 0, frame.Length);
            }
            catch (Exception) { }
        }

        /// <summary>Broadcast a discovery ping and collect whatever lobbies answer.</summary>
        public static async Task<List<Found_Lobby>> Discover(int millis = 1200)
        {
            List<Found_Lobby> found = new List<Found_Lobby>();
            UdpClient udp = null;
            try
            {
                udp = new UdpClient { EnableBroadcast = true };
                byte[] ping = Encoding.UTF8.GetBytes(Net_Protocol.DiscoveryPing);
                await udp.SendAsync(ping, ping.Length,
                    new IPEndPoint(IPAddress.Broadcast, Net_Protocol.DiscoveryPort));

                using CancellationTokenSource stop = new CancellationTokenSource(millis);
                while (!stop.IsCancellationRequested)
                {
                    UdpReceiveResult res;
                    try { res = await udp.ReceiveAsync(stop.Token); }
                    catch (Exception) { break; }

                    string[] parts = Encoding.UTF8.GetString(res.Buffer).Split('|');
                    if (parts.Length < 5 || parts[0] != Net_Protocol.DiscoveryPing) continue;

                    string addr = res.RemoteEndPoint.Address.ToString();
                    if (found.Exists(f => f.Address == addr)) continue;

                    Int32.TryParse(parts[2], out int players);
                    Int32.TryParse(parts[3], out int seats);
                    Int32.TryParse(parts[4], out int port);

                    found.Add(new Found_Lobby
                    {
                        Host = parts[1],
                        Address = addr,
                        Players = players,
                        Seats = seats,
                        Port = port == 0 ? Net_Protocol.GamePort : port
                    });
                }
            }
            catch (Exception) { }
            finally { udp?.Dispose(); }
            return found;
        }

        public void Dispose()
        {
            cts.Cancel();
            try { tcp?.Close(); } catch (Exception) { }
            cts.Dispose();
        }
    }
}
