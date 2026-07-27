using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Fool_WPF.Net;

namespace Fool_WPF
{
    /// <summary>Raised once a match is ready to deal. Either host or client side.</summary>
    delegate void Match_Ready(Game_Setup setup, Game_Host host, Game_Client client);

    /// <summary>
    /// Логика взаимодействия для Lobby_Window.xaml
    /// Host a lobby or join one. The host owns the settings; joiners see them read-only and
    /// wait to be dealt in.
    /// </summary>
    public partial class Lobby_Window : UserControl
    {
        public event BackBtn_Pressed BackBtn_Pressed;
        internal event Match_Ready Ready;

        readonly Game_Setup setup = new Game_Setup();
        Game_Host host;
        Game_Client client;
        List<Found_Lobby> found = new List<Found_Lobby>();
        bool hosting;

        public Lobby_Window()
        {
            InitializeComponent();
            nameTb.Text = (Environment.UserName ?? "PLAYER").ToUpperInvariant();
            Host_Mode(null, null);
        }

        // ---------- mode ----------

        void Host_Mode(object sender, RoutedEventArgs e)
        {
            Shutdown();
            hosting = true;
            hostPane.Visibility = Visibility.Visible;
            joinPane.Visibility = Visibility.Collapsed;
            connectBtn.Visibility = Visibility.Collapsed;
            startBtn.Content = "START MATCH";
            titleTb.Text = "HOST A LOBBY";
            addrTb.Text = "checking…";
            Open_Lobby();
        }

        void Join_Mode(object sender, RoutedEventArgs e)
        {
            Shutdown();
            hosting = false;
            hostPane.Visibility = Visibility.Collapsed;
            joinPane.Visibility = Visibility.Visible;
            connectBtn.Visibility = Visibility.Visible;
            startBtn.IsEnabled = false;
            startBtn.Content = "WAITING FOR HOST";
            titleTb.Text = "JOIN A LOBBY";
            Show_Seats(new List<string>());
            Status("Scan the network, or type the host's address.");
            Scan_Pressed(null, null);
        }

        // ---------- hosting ----------

        void Open_Lobby()
        {
            Read_Setup();
            try
            {
                host = new Game_Host(nameTb.Text, setup);
                host.Roster_Changed += () => Dispatcher.Invoke(Refresh_Host);
                host.Peer_Joined += n => Dispatcher.Invoke(() => Status(n + " joined."));
                host.Peer_Left += n => Dispatcher.Invoke(() => Status(n + " left."));
                host.Reach_Known += () => Dispatcher.Invoke(Show_Reach);
                host.Start();
                lanTb.Text = Game_Host.Local_Address();
                Refresh_Host();
                Status("Lobby open on port " + Net_Protocol.GamePort + ". Waiting for players.");
            }
            catch (Exception ex)
            {
                host = null;
                Status("Could not open the lobby: " + ex.Message);
                startBtn.IsEnabled = false;
            }
        }

        void Refresh_Host()
        {
            if (host == null) return;
            Show_Seats(host.Roster());
            startBtn.IsEnabled = true;   // bots fill any seat nobody took
        }

        /// <summary>
        /// Report whether people outside the LAN can actually get in. The address alone is not
        /// enough - if the router refused to forward the port, saying so is the difference
        /// between a confusing failure and a two-minute fix.
        /// </summary>
        void Show_Reach()
        {
            if (host?.Mapper == null) return;
            Port_Mapper m = host.Mapper;

            string shown = m.PublicAddress;
            addrTb.Text = String.IsNullOrEmpty(shown) ? "unavailable" : shown;
            copyBtn.IsEnabled = !String.IsNullOrEmpty(shown);

            switch (m.Status)
            {
                case Reach.Mapped:
                    reachDot.Fill = (System.Windows.Media.Brush)FindResource("Br.Ok");
                    reachTb.Text = "Port " + m.Port + " opened on your router. Share the address above.";
                    break;

                case Reach.AlreadyOpen:
                    reachDot.Fill = (System.Windows.Media.Brush)FindResource("Br.Ok");
                    reachTb.Text = "This machine is directly reachable on port " + m.Port + ".";
                    break;

                default:
                    reachDot.Fill = (System.Windows.Media.Brush)FindResource("Br.Bad");
                    reachTb.Text = "Your router would not open the port by itself. For internet play, "
                                 + "forward TCP " + m.Port + " to " + m.LocalAddress
                                 + " in the router settings — or turn UPnP on there. Same-network play works regardless.";
                    break;
            }
        }

        void Setup_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized || !hosting) return;
            Read_Setup();
            host?.Update_Setup(setup);
            Refresh_Host();
        }

        void Read_Setup()
        {
            setup.DeckSize = deck54.IsChecked == true ? 54 : 36;
            setup.PlayerCount = p4.IsChecked == true ? 4 : p3.IsChecked == true ? 3 : 2;
            setup.Level = dEasy.IsChecked == true ? Difficulty.Easy
                        : dHard.IsChecked == true ? Difficulty.Hard
                        : dVeryHard.IsChecked == true ? Difficulty.VeryHard
                        : Difficulty.Medium;
        }

        // ---------- joining ----------

        async void Scan_Pressed(object sender, RoutedEventArgs e)
        {
            scanBtn.IsEnabled = false;
            Status("Scanning…");
            found = await Game_Client.Discover();
            lobbyList.ItemsSource = found;
            scanBtn.IsEnabled = true;
            Status(found.Count == 0
                ? "No lobbies found. Enter the host's address instead."
                : found.Count + " lobby(s) found.");
        }

        void Lobby_Picked(object sender, MouseButtonEventArgs e)
        {
            if (lobbyList.SelectedItem is Found_Lobby f)
            {
                addrInput.Text = f.Address;
                Connect_Pressed(null, null);
            }
        }

        async void Connect_Pressed(object sender, RoutedEventArgs e)
        {
            if (client != null) { client.Dispose(); client = null; }

            string address = addrInput.Text.Trim();
            int port = Net_Protocol.GamePort;
            if (address.Contains(':'))
            {
                string[] bits = address.Split(':');
                address = bits[0];
                Int32.TryParse(bits[1], out port);
            }
            if (address.Length == 0) { Status("Enter an address first."); return; }

            connectBtn.IsEnabled = false;
            Status("Connecting to " + address + "…");

            client = new Game_Client(nameTb.Text);
            client.Lobby_Updated += l => Dispatcher.Invoke(() => Show_Lobby(l));
            client.Game_Started += () => Dispatcher.Invoke(Client_Start);
            client.Disconnected += why => Dispatcher.Invoke(() =>
            {
                Status(why);
                startBtn.Content = "WAITING FOR HOST";
                startBtn.IsEnabled = false;
            });

            string error = await client.Connect(address, port);
            connectBtn.IsEnabled = true;

            if (error != null) { Status(error); client.Dispose(); client = null; return; }
            Status("Connected. Waiting for the host to start.");
        }

        void Show_Lobby(Lobby_Dto l)
        {
            if (l == null) return;
            Show_Seats(new List<string>(l.Players));
            setup.DeckSize = l.DeckSize;
            setup.PlayerCount = l.PlayerCount;
            setup.Level = (Difficulty)l.Difficulty;
            Status("In " + l.HostName + "'s lobby — " + l.DeckSize + " cards, "
                   + l.PlayerCount + " seats. You are seat " + (l.YourSeat + 1) + ".");
        }

        void Client_Start()
        {
            Ready?.Invoke(setup, null, client);
        }

        // ---------- shared ----------

        void Show_Seats(List<string> names)
        {
            List<string> rows = new List<string>();
            for (int i = 0; i < names.Count; i++)
                rows.Add((i + 1) + "   " + names[i]);
            seatList.ItemsSource = rows;
        }

        void Status(string s) => statusTb.Text = s;

        void Start_Pressed(object sender, RoutedEventArgs e)
        {
            if (!hosting || host == null) return;
            Read_Setup();
            host.Update_Setup(setup);
            host.Broadcast_Start();
            Ready?.Invoke(setup, host, null);
        }

        /// <summary>
        /// Put "address:port" on the clipboard, ready to paste to whoever is joining. The port
        /// goes with it because the join box accepts host:port, so the other player can paste
        /// the whole thing without knowing what a port is.
        /// </summary>
        void Copy_Pressed(object sender, RoutedEventArgs e)
        {
            if (host?.Mapper == null) return;
            string address = host.Mapper.PublicAddress;
            if (String.IsNullOrEmpty(address)) return;

            string full = address + ":" + host.Mapper.Port;

            // The clipboard is shared with every other process, so opening it can genuinely
            // fail. Retry briefly rather than throwing in the player's face.
            bool copied = false;
            for (int attempt = 0; attempt < 5 && !copied; attempt++)
            {
                try
                {
                    Clipboard.SetDataObject(full, true);
                    copied = true;
                }
                catch (System.Runtime.InteropServices.COMException)
                {
                    System.Threading.Thread.Sleep(60);
                }
            }

            copyTb.Text = copied ? "COPIED" : "BUSY";
            Status(copied
                ? "Copied " + full + " — send that to whoever is joining."
                : "Something else is holding the clipboard. Try again.");

            DispatcherTimer back = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
            back.Tick += (s, ev) => { back.Stop(); copyTb.Text = "COPY"; };
            back.Start();
        }

        void close_Pressed(object sender, RoutedEventArgs e)
        {
            Shutdown();
            BackBtn_Pressed?.Invoke();
        }

        /// <summary>Drop any socket we own. Called when switching mode and when leaving.</summary>
        internal void Shutdown()
        {
            host?.Dispose(); host = null;
            client?.Dispose(); client = null;
        }
    }
}
