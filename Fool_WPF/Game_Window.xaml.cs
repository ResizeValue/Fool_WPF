using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Fool_WPF
{
    /// <summary>
    /// Логика взаимодействия для Game_Window.xaml
    ///
    /// Rewritten for 2-4 seats. The original kept two hands and drove the whole turn out of
    /// animation Completed callbacks, which made anything beyond a duel impossible. State now
    /// lives in a list of players and an explicit phase; animations are cosmetic only.
    /// </summary>
    public partial class Game_Window : UserControl
    {
        enum Phase { Dealing, Attack, Defend, Resolving, Over }

        const double CardW = 100, CardH = 150;
        const int MaxAttacks = 6;

        readonly MediaPlayer music = new MediaPlayer();
        readonly Settings set = new Settings();
        readonly Random rng = new Random();

        Game_Setup setup = new Game_Setup();
        Fool_Ai ai;

        List<Player> players = new List<Player>();
        List<Card> deck = new List<Card>();
        List<Card> discard = new List<Card>();
        List<Attack> table = new List<Attack>();

        Card trumpCard;
        int trump;
        bool trumpTaken;          // trump card has been drawn into a hand

        int attackerSeat, defenderSeat;
        Phase phase = Phase.Dealing;

        readonly List<Card> selected = new List<Card>();
        int score, turnNo = 1;
        bool humanTook;           // defender chose to pick the table up

        // networking; both null in single player
        Net.Game_Host netHost;
        Net.Game_Client netClient;
        int localSeat;            // which seat this machine plays; always 0 when hosting
        int netDeckLeft, netDiscard;
        bool netMyMove;           // client: the host says it is our turn
        bool netOverShown;        // client: the result screen is already up

        bool Hosting => netHost != null;
        bool Joining => netClient != null;

        public Game_Window() : this(new Game_Setup()) { }

        internal Game_Window(Game_Setup config) : this(config, null, null) { }

        internal Game_Window(Game_Setup config, Net.Game_Host host, Net.Game_Client client)
        {
            InitializeComponent();
            setup = config ?? new Game_Setup();
            ai = new Fool_Ai(setup.Level, rng);
            netHost = host;
            netClient = client;
            SizeChanged += Scale_Chrome;
            MusicP_Init();

            if (Hosting)
            {
                netHost.Input_Received += Net_Input;
                Loaded += (s, e) => Start_New();
            }
            else if (Joining)
            {
                localSeat = Math.Max(0, netClient.Seat);
                netClient.State_Received += s => Dispatcher.Invoke(() => Net_State(s));
                netClient.Disconnected += why => Dispatcher.Invoke(() => Net_Dropped(why));
                Loaded += (s, e) =>
                {
                    modeTag.Text = "MULTIPLAYER  ·  SEAT " + (localSeat + 1);
                    Prompt("WAITING FOR THE HOST");
                };
            }
            else
            {
                Loaded += (s, e) => Start_New();
            }
        }

        bool Is_Local(int seat) => seat == localSeat;
        bool Is_Bot(int seat) => seat >= 0 && seat < players.Count && players[seat].IsBot;

        public Game_Window(string fileName)
        {
            InitializeComponent();
            Loaded += (s, e) => Load_Game(fileName);
            SizeChanged += Scale_Chrome;
            MusicP_Init();
        }

        /// <summary>
        /// The board scales with the Viewbox, but the HUD strip and menu tab sit outside it so
        /// they can span the window. Scale them by hand to match, or they read as postage stamps
        /// on a large display.
        /// </summary>
        void Scale_Chrome(object sender, SizeChangedEventArgs e)
        {
            double k = Math.Max(0.85, Math.Min(2.2, ActualHeight / 880.0));
            hudScale.ScaleX = hudScale.ScaleY = k;
            tabScale.ScaleX = tabScale.ScaleY = k;
            hudBar.Height = 42 * k;
            stageBox.Margin = new Thickness(0, 0, 0, 42 * k);
        }

        // ================= setup =================

        void Start_New()
        {
            modeTag.Text = setup.DeckSize + " CARDS  ·  " + setup.PlayerCount + "P  ·  "
                         + Game_Setup.Name(setup.Level);

            Build_Players();
            Build_Deck();
            Seat_Layout();

            attackerSeat = 0;
            defenderSeat = Next_Seat(0);

            Deal_To_Six(() =>
            {
                turnNo = 1;
                Begin_Attack();
            });
        }

        void Build_Players()
        {
            players.Clear();

            if (Hosting)
            {
                // Seats a peer connected to are remote humans; the rest are bots.
                List<string> roster = netHost.Roster();
                HashSet<int> remote = new HashSet<int>(netHost.Remote_Seats());
                for (int i = 0; i < setup.PlayerCount; i++)
                {
                    // Keep the real name even on our own seat: it travels in snapshots, and
                    // "YOU" is substituted per recipient. Naming seat 0 "YOU" here made every
                    // client label the host "YOU".
                    string name = i < roster.Count ? roster[i] : "BOT";
                    Player p = new Player(i, i == 0, name);
                    p.IsRemote = remote.Contains(i);
                    p.IsBot = i != 0 && !p.IsRemote;
                    if (p.IsBot) p.Name = "BOT-" + (char)('A' + i - 1);
                    players.Add(p);
                }
                return;
            }

            players.Add(new Player(0, true, "YOU") { IsBot = false });
            string[] botNames = { "BOT-A", "BOT-B", "BOT-C" };
            for (int i = 1; i < setup.PlayerCount; i++)
                players.Add(new Player(i, false, botNames[i - 1]));
        }

        void Build_Deck()
        {
            deck.Clear();
            discard.Clear();

            for (int suit = 0; suit < Card_Suit.Count; suit++)
                for (int rank = setup.LowestRank; rank <= Card_Rank.Ace; rank++)
                    deck.Add(Make_Card(rank, suit));

            if (setup.HasJokers)
            {
                deck.Add(Make_Card(Card_Rank.Joker, Card_Suit.Joker));
                deck.Add(Make_Card(Card_Rank.Joker, Card_Suit.Joker));
            }

            Shuffle(deck);

            // Bottom card of the deck sets the trump and stays visible until it is drawn last.
            trumpCard = deck.FirstOrDefault(c => c.Suit != Card_Suit.Joker) ?? deck[0];
            deck.Remove(trumpCard);
            deck.Add(trumpCard);                     // trump is always drawn last
            trump = trumpCard.Suit;

            TrumpImg.Source = trumpCard.Img.Source;
            Card_Fx.Breathe(TrumpImg, Accent(), 0.3, 0.8);
            Update_Counts();
        }

        Card Make_Card(int rank, int suit)
        {
            Image img = new Image { Source = Card_Images.Face(rank, suit) };
            Card c = new Card(rank, suit, img);
            c.Card_Select += Card_Clicked;
            return c;
        }

        void Shuffle(List<Card> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                Card t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }

        /// <summary>
        /// Assign each seat a canvas and nameplate. The local player always gets the hand at the
        /// bottom and the others fan out clockwise from there, so a client sitting in seat 2
        /// still sees itself at the bottom of its own screen.
        /// </summary>
        void Seat_Layout()
        {
            Canvas[] fields;
            Border[] tags;
            switch (players.Count)
            {
                case 3: fields = new[] { SeatL, SeatR }; tags = new[] { TagL, TagR }; break;
                case 4: fields = new[] { SeatL, SeatT, SeatR }; tags = new[] { TagL, TagT, TagR }; break;
                default: fields = new[] { SeatT }; tags = new[] { TagT }; break;
            }

            TagL.Visibility = TagT.Visibility = TagR.Visibility = Visibility.Collapsed;

            players[localSeat].Field = HandField;

            for (int step = 1; step < players.Count; step++)
            {
                int seat = (localSeat + step) % players.Count;
                players[seat].Field = fields[step - 1];
                tags[step - 1].Visibility = Visibility.Visible;
                Name_Of(tags[step - 1]).Text = players[seat].Name;
            }
        }

        TextBlock Name_Of(Border tag) =>
            tag == TagL ? TagL_Name : tag == TagT ? TagT_Name : TagR_Name;
        TextBlock Count_Of(Border tag) =>
            tag == TagL ? TagL_Cnt : tag == TagT ? TagT_Cnt : TagR_Cnt;
        System.Windows.Shapes.Path Dot_Of(Border tag) =>
            tag == TagL ? TagL_Dot : tag == TagT ? TagT_Dot : TagR_Dot;

        Border Tag_For(Player p)
        {
            if (p.Field == SeatL) return TagL;
            if (p.Field == SeatT) return TagT;
            if (p.Field == SeatR) return TagR;
            return null;
        }

        static Color Accent() => Color.FromRgb(0xFF, 0x8C, 0x00);
        static Color Ok() => Color.FromRgb(0x00, 0xFF, 0x66);
        static Color Bad() => Color.FromRgb(0xFF, 0x3B, 0x30);
        static Color Cyan() => Color.FromRgb(0x00, 0xE5, 0xFF);

        // ================= dealing =================

        int Next_Seat(int seat)
        {
            for (int step = 1; step <= players.Count; step++)
            {
                int s = (seat + step) % players.Count;
                if (players[s].StillIn) return s;
            }
            return seat;
        }

        void Deal_To_Six(Action done)
        {
            phase = Phase.Dealing;
            List<Player> order = Draw_Order();
            List<Card> dealt = new List<Card>();

            foreach (Player p in order)
            {
                while (p.Hand.Count < 6 && deck.Count > 0)
                {
                    Card c = deck[0];
                    deck.RemoveAt(0);
                    if (c == trumpCard) trumpTaken = true;
                    p.Hand.Add(c);
                    dealt.Add(c);
                }
            }

            Point from = Point_Of(deckImg);
            Update_Counts();
            Render_All_Hands();
            UpdateLayout();                 // so the cards' landing spots are already measured

            Fly_Many(dealt, from, 0.06, Card_Fx.Deal, done);
        }

        List<Player> Draw_Order()
        {
            List<Player> order = new List<Player>();
            for (int i = 0; i < players.Count; i++)
            {
                int s = (attackerSeat + i) % players.Count;
                if (s != defenderSeat && players[s].StillIn) order.Add(players[s]);
            }
            if (players[defenderSeat].StillIn) order.Add(players[defenderSeat]);
            return order;
        }

        void After(double seconds, Action a)
        {
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            t.Tick += (s, e) => { t.Stop(); a(); };
            t.Start();
        }

        // ================= rendering =================

        void Render_All_Hands()
        {
            foreach (Player p in players) Render_Hand(p);
            Update_Counts();
        }

        void Render_Hand(Player p)
        {
            if (p.Field == null) return;
            p.Field.Children.Clear();
            if (p.Hand.Count == 0) return;

            // A card may still be parented to the flight layer or the table; adding it to a
            // second panel without detaching it first throws.
            foreach (Card c in p.Hand)
                if (c.Bord.Parent is Panel other && other != p.Field)
                    other.Children.Remove(c.Bord);

            if (p.IsHuman) p.Hand.Sort();

            bool side = p.Field == SeatL || p.Field == SeatR;
            double scale = p.IsHuman ? 1.0 : 0.6;
            double w = CardW * scale, h = CardH * scale;
            double fieldW = p.Field.ActualWidth > 0 ? p.Field.ActualWidth : 180;

            for (int i = 0; i < p.Hand.Count; i++)
            {
                Card c = p.Hand[i];

                c.Reset_Visual();

                if (p.IsHuman)
                {
                    c.Show_Image();
                    c.Use = true;
                    bool picked = selected.Contains(c);
                    c.Style = (Style)FindResource(picked ? "BorderStyleChoose" : "BorderStyleHand");
                    c.Bord.Width = picked ? 112 : CardW;
                    c.Bord.Height = picked ? 168 : CardH;
                }
                else
                {
                    c.set_BackImage();
                    c.Use = false;
                    c.Style = (Style)FindResource("BorderStandartStyle");
                    c.Bord.Width = w;
                    c.Bord.Height = h;
                }

                double t = p.Hand.Count == 1 ? 0.5 : i / (double)(p.Hand.Count - 1);
                double bow = (t - 0.5) * 2;
                double x, y, tilt;

                if (side)
                {
                    // Side seats stack downward: a horizontal row would run into the menu tab
                    // on the left and the trump slot on the right. Kept short so the stack
                    // clears the DISCARD / TRUMP captions below it.
                    double step = Math.Min(26, (196 - h) / Math.Max(1, p.Hand.Count - 1));
                    x = fieldW / 2 - w / 2 + bow * 9;
                    y = 26 + step * i;
                    tilt = bow * 6;
                }
                else if (p.IsHuman)
                {
                    // Centred on the stage, not offset toward one side. The fan is capped
                    // narrow enough that even a picked-up table stays clear of the action
                    // button in the right-hand column.
                    double avail = fieldW - 600;
                    double step = Math.Min(92, (avail - w) / Math.Max(1, p.Hand.Count - 1));
                    double total = w + step * (p.Hand.Count - 1);
                    x = fieldW / 2 - total / 2 + step * i;
                    y = 40 + bow * bow * 26;
                    tilt = bow * 5;
                }
                else
                {
                    double step = Math.Min(w * 0.56, (fieldW - 60 - w) / Math.Max(1, p.Hand.Count - 1));
                    double total = w + step * (p.Hand.Count - 1);
                    x = fieldW / 2 - total / 2 + step * i;
                    y = 30;
                    tilt = bow * 4;
                }

                c.Bord.RenderTransformOrigin = new Point(0.5, 1);
                c.Bord.RenderTransform = new RotateTransform(tilt);
                Panel.SetZIndex(c.Bord, 99 + i);

                p.Field.Children.Add(c.Bord);
                Canvas.SetLeft(c.Bord, x);
                Canvas.SetTop(c.Bord, y);
            }
        }

        void Update_Counts()
        {
            int deckLeft = Joining ? netDeckLeft : deck.Count;
            int discarded = Joining ? netDiscard : discard.Count;

            dcount_tb.Text = deckLeft.ToString();
            hcount_tb.Text = players.Count > localSeat ? players[localSeat].Hand.Count.ToString() : "0";
            score_tb.Text = score.ToString();

            deckImg.Visibility = deckLeft > 1 ? Visibility.Visible : Visibility.Hidden;
            TrumpImg.Visibility = trumpTaken ? Visibility.Hidden : Visibility.Visible;
            hang_Img.Visibility = discarded > 0 ? Visibility.Visible : Visibility.Hidden;

            for (int i = 0; i < players.Count; i++)
            {
                if (i == localSeat) continue;
                Border tag = Tag_For(players[i]);
                if (tag == null) continue;
                Count_Of(tag).Text = players[i].Finished ? "OUT" : players[i].Hand.Count.ToString();
                bool active = i == attackerSeat || i == defenderSeat;
                Dot_Of(tag).Opacity = active ? 1 : 0.25;
                Dot_Of(tag).Fill = new SolidColorBrush(i == defenderSeat ? Ok() : Accent());
                tag.BorderBrush = new SolidColorBrush(
                    active ? Color.FromArgb(0xB0, 0xFF, 0x8C, 0x00) : Color.FromArgb(0x40, 0xFF, 0x8C, 0x00));
            }
        }

        // ================= table layout =================

        /// <summary>
        /// Attacks fan out across the table in a shallow arc, each pair tilted a little, so a
        /// busy table still reads as separate duels rather than a rigid grid.
        /// </summary>
        void Render_Table()
        {
            TableField.Children.Clear();
            if (table.Count == 0)
            {
                tableHint.Visibility = Visibility.Visible;
                return;
            }
            tableHint.Visibility = Visibility.Collapsed;

            double w = TableField.ActualWidth > 0 ? TableField.ActualWidth : 700;
            double h = TableField.ActualHeight > 0 ? TableField.ActualHeight : 380;

            int n = table.Count;
            int perRow = n <= 3 ? n : (int)Math.Ceiling(n / 2.0);
            int rows = n <= 3 ? 1 : 2;

            for (int i = 0; i < n; i++)
            {
                Attack a = table[i];
                int row = i / perRow;
                int col = i % perRow;
                int inRow = Math.Min(perRow, n - row * perRow);

                double spacing = Math.Min(150, (w - 150) / Math.Max(1, inRow));
                double rowW = spacing * (inRow - 1);
                double x = w / 2 - rowW / 2 + spacing * col - CardW / 2;

                double rowY = rows == 1 ? h / 2 - CardH / 2 : (row == 0 ? h * 0.30 : h * 0.60) - CardH / 2;
                double bow = inRow == 1 ? 0 : (col / (double)(inRow - 1) - 0.5) * 2;
                double y = rowY - bow * bow * 14 + 14;

                Place(a.Card, x, y, bow * 4, 100 + i * 2);

                if (a.Answer != null)
                {
                    // the answering card lands across the attack, offset and rolled over
                    Place(a.Answer, x + 26, y + 30, bow * 4 + 11, 101 + i * 2);
                }
            }
        }

        void Place(Card c, double x, double y, double angle, int z)
        {
            // A card arriving from a hovered hand still carries held size/glow animations that
            // would outrank the table style, leaving it oversized and lit on top of whatever
            // beat it. Clear them before restyling.
            c.Reset_Visual();
            c.Style = (Style)FindResource("BorderStandartStyle");
            c.Bord.Width = CardW;
            c.Bord.Height = CardH;
            c.Bord.RenderTransformOrigin = new Point(0.5, 0.5);
            c.Bord.RenderTransform = new RotateTransform(angle);
            Panel.SetZIndex(c.Bord, z);
            if (c.Bord.Parent is Panel old) old.Children.Remove(c.Bord);
            TableField.Children.Add(c.Bord);
            Canvas.SetLeft(c.Bord, x);
            Canvas.SetTop(c.Bord, y);
        }

        // ================= card flight =================

        /// <summary>Top-left of an element in the flight layer's coordinates.</summary>
        Point Point_Of(FrameworkElement el)
        {
            try { return el.TransformToVisual(SystemField).Transform(new Point(0, 0)); }
            catch (InvalidOperationException) { return new Point(0, 0); }
        }

        /// <summary>
        /// Move a card that has already been re-laid-out into its new home, but show it
        /// travelling there: lift it into the flight layer, arc it across, then hand it back to
        /// the panel it belongs to at the position layout picked.
        /// </summary>
        void Fly_Card(Card c, Point from, Duration d, double lift, Action done)
        {
            Panel home = c.Bord.Parent as Panel;
            if (home == null) { done?.Invoke(); return; }

            double hx = Canvas.GetLeft(c.Bord), hy = Canvas.GetTop(c.Bord);
            if (Double.IsNaN(hx)) hx = 0;
            if (Double.IsNaN(hy)) hy = 0;

            Point to = Point_Of(c.Bord);
            int z = Panel.GetZIndex(c.Bord);

            home.Children.Remove(c.Bord);
            SystemField.Children.Add(c.Bord);
            Panel.SetZIndex(c.Bord, 5000);

            Card_Fx.Fly(c.Bord, from, to, d, lift, 0, () =>
            {
                c.Bord.BeginAnimation(Canvas.LeftProperty, null);
                c.Bord.BeginAnimation(Canvas.TopProperty, null);
                SystemField.Children.Remove(c.Bord);
                if (c.Bord.Parent == null) home.Children.Add(c.Bord);
                Panel.SetZIndex(c.Bord, z);
                Canvas.SetLeft(c.Bord, hx);
                Canvas.SetTop(c.Bord, hy);
                done?.Invoke();
            });
        }

        /// <summary>Fly a batch out of one point, staggered, and call back once all have landed.</summary>
        void Fly_Many(List<Card> cards, Point from, double stagger, Duration d, Action done)
        {
            if (cards.Count == 0) { After(0.05, done); return; }

            int remaining = cards.Count;
            for (int i = 0; i < cards.Count; i++)
            {
                Card c = cards[i];
                After(i * stagger, () => Fly_Card(c, from, d, 26, () =>
                {
                    if (--remaining == 0) done();
                }));
            }
        }

        /// <summary>
        /// Clear cards off the table toward a target - the discard pile, or whoever just picked
        /// the table up. They tumble on the way out.
        /// </summary>
        void Sweep_To(List<Card> cards, Point target, Action done)
        {
            if (cards.Count == 0) { After(0.05, done); return; }

            int remaining = cards.Count;
            foreach (Card card in cards)
            {
                Card c = card;
                Point from = Point_Of(c.Bord);
                if (c.Bord.Parent is Panel home) home.Children.Remove(c.Bord);
                SystemField.Children.Add(c.Bord);
                Panel.SetZIndex(c.Bord, 5000);

                Card_Fx.Fly(c.Bord, from, target, Card_Fx.Sweep, 40, rng.Next(-180, 180), () =>
                {
                    c.Bord.BeginAnimation(Canvas.LeftProperty, null);
                    c.Bord.BeginAnimation(Canvas.TopProperty, null);
                    c.Bord.RenderTransform = null;
                    SystemField.Children.Remove(c.Bord);
                    if (--remaining == 0) done();
                });
            }
        }

        Point Centre_Of(Card c, UIElement space)
        {
            try
            {
                GeneralTransform t = c.Bord.TransformToVisual(space);
                return t.Transform(new Point(c.Bord.ActualWidth / 2, c.Bord.ActualHeight / 2));
            }
            catch (InvalidOperationException)
            {
                return new Point(0, 0);
            }
        }

        // ================= phases =================

        void Begin_Attack()
        {
            phase = Phase.Attack;
            humanTook = false;
            Update_Counts();
            Push();

            if (Is_Local(attackerSeat)) Prompt("PLAY A CARD");
            else if (Is_Bot(attackerSeat)) After(Think(), Ai_Attack);
            else Prompt("WAITING FOR " + players[attackerSeat].Name);
        }

        double Think() => 0.5 + rng.NextDouble() * (setup.Level == Difficulty.Easy ? 0.9 : 0.6);

        void Prompt(string s)
        {
            endBnt_tb.Text = s;

            // Seat 0 is only "us" when hosting. A guest sits wherever the host put it, so
            // testing against 0 left the whole action button dead for every joiner.
            bool mine = Is_Local(attackerSeat) || Is_Local(defenderSeat);
            actBtn.IsEnabled = Joining ? netMyMove : mine;
        }

        Board_View View() => new Board_View
        {
            Trump = trump,
            DeckLeft = deck.Count,
            TrumpVisible = !trumpTaken,
            Table = table,
            Discard = discard,
            HandSizes = players.Select(p => p.Hand.Count).ToArray(),
            DefenderSeat = defenderSeat
        };

        void Ai_Attack()
        {
            Player at = players[attackerSeat];
            Card c = table.Count == 0
                ? ai.ChooseAttack(at.Hand, View())
                : ai.ChooseThrowIn(at.Hand, View(), Attack_Room());

            if (c == null) { Attack_Over(); return; }

            Play_Attack(at, c, () =>
            {
                if (table.Count == 0 || Attack_Room() <= 0) { Begin_Defend(); return; }
                Begin_Defend();
            });
        }

        int Attack_Room()
        {
            int cap = Math.Min(MaxAttacks, players[defenderSeat].Hand.Count + Unanswered());
            return Math.Max(0, cap - table.Count);
        }

        int Unanswered() => table.Count(a => !a.Beaten);

        void Play_Attack(Player p, Card c, Action done)
        {
            Point from = Point_Of(c.Bord);          // where it sits in the hand right now

            p.Hand.Remove(c);
            Attack a = new Attack(c, table.Count);
            table.Add(a);

            c.Show_Image();
            c.Use = true;
            Render_Hand(p);
            Render_Table();
            Update_Counts();

            // Push the moment the card lands in state, not when the flight ends. A round can
            // resolve straight out of the callback below without passing through anything that
            // pushes, and then a guest never sees this card at all. Resolving also freezes
            // input at both ends for the duration of the flight.
            phase = Phase.Resolving;
            Push();
            UpdateLayout();

            Sound_CardPlaced();

            Fly_Card(c, from, Card_Fx.Play, 52, () =>
            {
                Point at = Centre_Of(c, FxField);
                Card_Fx.Impact(FxField, at, c.isTrump(trump) ? Accent() : Cyan(), 0.8);

                if (!p.IsBot)
                {
                    int gain = 10 * (c.Index + 1);
                    p.Score += gain;
                    if (p.IsHuman)
                    {
                        score = p.Score;
                        Card_Fx.FloatText(FxField, at, "+" + gain, Accent(), 17);
                        Update_Counts();
                    }
                }
                After(0.1, done);
            });
        }

        void Begin_Defend()
        {
            if (Unanswered() == 0) { Attack_Continue(); return; }

            phase = Phase.Defend;
            Update_Counts();
            Push();

            if (Is_Local(defenderSeat)) Prompt("BEAT IT  ·  OR TAKE");
            else if (Is_Bot(defenderSeat)) After(Think(), Ai_Defend);
            else Prompt("WAITING FOR " + players[defenderSeat].Name);
        }

        void Ai_Defend()
        {
            Player def = players[defenderSeat];
            Attack open = table.FirstOrDefault(a => !a.Beaten);
            if (open == null) { Attack_Continue(); return; }

            Card answer = ai.ChooseDefence(def.Hand, open.Card, View());
            if (answer == null) { Take_Table(); return; }

            Beat(def, open, answer, () => Begin_Defend());
        }

        void Beat(Player p, Attack a, Card answer, Action done)
        {
            Point from = Point_Of(answer.Bord);

            p.Hand.Remove(answer);
            a.Answer = answer;
            answer.Show_Image();

            Render_Hand(p);
            Render_Table();
            Update_Counts();

            // Same reason as Play_Attack: with nobody able to throw in, Begin_Defend runs
            // through to End_Round without a single push, so the answer was never sent and the
            // attack appeared to vanish unbeaten.
            phase = Phase.Resolving;
            Push();
            UpdateLayout();

            Sound_CardPlaced();

            // A beat comes down harder than a placement: less arc, bigger burst.
            Fly_Card(answer, from, Card_Fx.Play, 34, () =>
            {
                Point at = Centre_Of(answer, FxField);
                Card_Fx.Impact(FxField, at, answer.isTrump(trump) ? Accent() : Ok(),
                               answer.Suit == Card_Suit.Joker ? 1.6 : 1.1);

                if (!p.IsBot)
                {
                    p.Score += 101;
                    if (p.IsHuman)
                    {
                        score = p.Score;
                        Card_Fx.FloatText(FxField, at, "+101", Ok(), 19);
                        Update_Counts();
                    }
                }
                After(0.1, done);
            });
        }

        /// <summary>All attacks answered - the attackers may pile more on.</summary>
        void Attack_Continue()
        {
            phase = Phase.Attack;

            if (Attack_Room() <= 0 || players[defenderSeat].Hand.Count == 0)
            {
                Attack_Over();
                return;
            }

            int next = Next_Thrower();
            if (next < 0) { Attack_Over(); return; }

            attackerSeat = next;
            Update_Counts();
            Push();

            if (Is_Local(next)) Prompt("THROW IN  ·  OR DONE");
            else if (Is_Bot(next)) After(Think(), Ai_Attack);
            else Prompt("WAITING FOR " + players[next].Name);
        }

        /// <summary>Anyone but the defender holding a rank already on the table.</summary>
        int Next_Thrower()
        {
            HashSet<int> ranks = new HashSet<int>();
            foreach (Attack a in table)
            {
                ranks.Add(a.Card.Index);
                if (a.Answer != null) ranks.Add(a.Answer.Index);
            }

            for (int i = 0; i < players.Count; i++)
            {
                int s = (defenderSeat + i) % players.Count;
                if (s == defenderSeat || !players[s].StillIn) continue;
                if (players[s].Hand.Any(c => ranks.Contains(c.Index))) return s;
            }
            return -1;
        }

        void Attack_Over()
        {
            if (Unanswered() > 0) { Begin_Defend(); return; }
            End_Round(false);
        }

        void Take_Table()
        {
            humanTook = Is_Local(defenderSeat);
            End_Round(true);
        }

        void End_Round(bool defenderTook)
        {
            phase = Phase.Resolving;
            selected.Clear();

            Player def = players[defenderSeat];
            List<Card> pile = new List<Card>();
            foreach (Attack a in table)
            {
                pile.Add(a.Card);
                if (a.Answer != null) pile.Add(a.Answer);
            }

            Point where = table.Count > 0 ? Centre_Of(table[0].Card, FxField) : new Point(0, 0);

            // where the pile is headed: the loser's seat, or the discard slot
            Point target;
            if (defenderTook)
            {
                foreach (Card c in pile)
                {
                    c.Use = false;
                    def.Hand.Add(c);
                }
                target = def.Field != null
                    ? Point_Of(def.Field)
                    : Point_Of(hang_Img);
                Card_Fx.Impact(FxField, where, Bad(), 1.7);
                Card_Fx.FloatText(FxField, where, def.Name + " TAKES " + pile.Count, Bad(), 21);
            }
            else
            {
                discard.AddRange(pile);
                target = Point_Of(hang_Img);
                Card_Fx.Impact(FxField, where, Ok(), 1.7);
                Card_Fx.FloatText(FxField, where, "BEATEN", Ok(), 21);

                // Pile discarded rather than taken. v1 gave the human 25 whenever it was not the
                // defender; keep that, just spread over every human seat.
                foreach (Player pl in players)
                    if (!pl.IsBot && pl.Seat != defenderSeat) pl.Score += 25;
                score = players[localSeat].Score;
            }

            table.Clear();
            Push();   // so the guests sweep the pile out with us, not a second later

            Sweep_To(pile, target, () =>
            {
                TableField.Children.Clear();
                Render_All_Hands();
                Render_Table();
                Update_Counts();
                Continue_Round(defenderTook);
            });
        }

        void Continue_Round(bool defenderTook)
        {
            After(0.2, () =>
            {
                // roles rotate: a successful defender attacks next, otherwise play passes over them
                int nextAttacker = defenderTook ? Next_Seat(defenderSeat) : defenderSeat;

                Deal_To_Six(() =>
                {
                    Retire_Finished();
                    if (Check_Over()) return;

                    attackerSeat = players[nextAttacker].StillIn ? nextAttacker : Next_Seat(nextAttacker);
                    defenderSeat = Next_Seat(attackerSeat);
                    turnNo++;
                    Begin_Attack();
                });
            });
        }

        void Retire_Finished()
        {
            if (deck.Count > 0) return;
            foreach (Player p in players)
                if (p.Hand.Count == 0) p.Finished = true;
        }

        bool Check_Over()
        {
            int left = players.Count(p => p.StillIn);
            if (left > 1) return false;

            phase = Phase.Over;
            Player loser = players.FirstOrDefault(p => p.StillIn);

            int result;
            if (loser == null) result = 3;                 // everyone emptied together
            else if (loser.IsHuman) result = 2;
            else result = 1;

            Push();   // without this the guests never learn the match ended and sit there

            Records_list rl = new Records_list();
            rl.AddRecord(score);
            rl.Save();

            GameResult_Window gw = new GameResult_Window(result, score + turnNo * 10);
            gw.BackBtn_Pressed += Gm_BackBtn_Pressed;
            gw.RetryBtn_Pressed += Gw_RetryBtn_Pressed;
            Window_Border.Child = gw;
            return true;
        }

        // ================= human input =================

        void Card_Clicked(object cardObj)
        {
            Card c = (Card)cardObj;
            if (phase == Phase.Over || phase == Phase.Resolving) return;

            // A guest decides nothing for itself: the host says whose move it is. Acting out of
            // turn used to send an intent the host quietly dropped, which is indistinguishable
            // from a dead click. Refuse it here so the card visibly says no.
            if (Joining && !netMyMove)
            {
                if (players[localSeat].Hand.Contains(c)) Card_Fx.Refuse(c.Bord);
                return;
            }

            // defending: pick a hand card, then click the attack it should beat
            if (Is_Local(defenderSeat) && phase == Phase.Defend)
            {
                if (players[localSeat].Hand.Contains(c))
                {
                    Toggle_Select(c, true);
                    return;
                }

                Attack target = table.FirstOrDefault(a => a.Card == c && !a.Beaten);
                if (target != null && selected.Count == 1)
                {
                    Card answer = selected[0];
                    if (Fool_Ai.Beats(answer, target.Card, trump))
                    {
                        if (Send_Intent_Beat(table.IndexOf(target), answer)) return;
                        selected.Clear();
                        Beat(players[localSeat], target, answer, Begin_Defend);
                    }
                    else
                    {
                        Card_Fx.Refuse(c.Bord);
                        Card_Fx.Impact(FxField, Centre_Of(c, FxField), Bad(), 0.7);
                    }
                }
                return;
            }

            // attacking: select one or more cards of the same rank
            if (Is_Local(attackerSeat) && phase == Phase.Attack && players[localSeat].Hand.Contains(c))
                Toggle_Select(c, false);
        }

        void Toggle_Select(Card c, bool single)
        {
            if (selected.Contains(c)) selected.Remove(c);
            else
            {
                if (single || (selected.Count > 0 && selected[0].Index != c.Index))
                    selected.Clear();
                selected.Add(c);
            }
            Highlight();
            Render_Hand(players[localSeat]);
        }

        /// <summary>Colour the table so it is obvious what the selected card can answer.</summary>
        void Highlight()
        {
            foreach (Attack a in table)
            {
                if (a.Beaten) continue;
                if (Is_Local(defenderSeat) && selected.Count == 1)
                    a.Card.Set_Glow(Fool_Ai.Beats(selected[0], a.Card, trump)
                        ? Theme_Colors.CanBeat : Theme_Colors.CannotBeat);
                else
                    a.Card.Set_Glow(null);
            }
        }

        void Table_Clicked(object sender, MouseButtonEventArgs e)
        {
            if (!Is_Local(attackerSeat) || phase != Phase.Attack || selected.Count == 0) return;
            if (Joining && !netMyMove) { Card_Fx.Refuse(tableFrame); return; }

            if (table.Count > 0 && !Rank_On_Table(selected[0].Index))
            {
                Card_Fx.Refuse(tableFrame);
                return;
            }
            if (selected.Count > Attack_Room())
            {
                Card_Fx.Refuse(tableFrame);
                return;
            }

            List<Card> play = new List<Card>(selected);
            if (Send_Intent_Attack(play)) return;
            selected.Clear();
            Play_Sequence(play, 0);
        }

        void Play_Sequence(List<Card> cards, int i)
        {
            if (i >= cards.Count) { Begin_Defend(); return; }
            Play_Attack(players[localSeat], cards[i], () => Play_Sequence(cards, i + 1));
        }

        bool Rank_On_Table(int rank)
        {
            return table.Any(a => a.Card.Index == rank || (a.Answer != null && a.Answer.Index == rank));
        }

        /// <summary>The one big button: play, throw in, finish the attack, or take.</summary>
        void Act_Clicked(object sender, RoutedEventArgs e)
        {
            if (phase == Phase.Defend && Is_Local(defenderSeat))
            {
                if (Joining) { netClient.Send_Take(); Prompt("SENT…"); return; }
                Take_Table();
                return;
            }

            if (phase == Phase.Attack && Is_Local(attackerSeat))
            {
                if (selected.Count > 0) { Table_Clicked(null, null); return; }
                if (table.Count == 0) { Card_Fx.Refuse(actBtn); return; }
                if (Joining) { netClient.Send_Done(); Prompt("SENT…"); return; }
                Attack_Over();
            }
        }

        // ================= menu / chrome =================

        void Border_MouseEnter(object sender, MouseEventArgs e)
        {
            bord_Menu.Child = init_Menu();
            ThicknessAnimation a = new ThicknessAnimation(new Thickness(-200, 0, 0, 0), new Thickness(0),
                TimeSpan.FromSeconds(0.22))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            bord_Menu.BeginAnimation(MarginProperty, a);

            DoubleAnimation fade = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(0.15));
            menuTab.BeginAnimation(OpacityProperty, fade);
        }

        void Border_MouseLeave(object sender, MouseEventArgs e)
        {
            ThicknessAnimation a = new ThicknessAnimation(new Thickness(0), new Thickness(-200, 0, 0, 0),
                TimeSpan.FromSeconds(0.22))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
            a.Completed += (s, ev) => bord_Menu.Child = null;
            bord_Menu.BeginAnimation(MarginProperty, a);

            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.2));
            menuTab.BeginAnimation(OpacityProperty, fade);
        }

        GameMenu_Window init_Menu()
        {
            GameMenu_Window gm = new GameMenu_Window();
            gm.RetryBtn_Pressed += Gw_RetryBtn_Pressed;
            gm.Savebtn_Pressed += Gm_Savebtn_Pressed;
            gm.LoadBtn_Pressed += Gm_LoadBtn_Pressed;
            gm.Settingbtn_Pressed += Gm_Settingbtn_Pressed;
            gm.BackBtn_Pressed += Gm_BackBtn_Pressed;
            return gm;
        }

        void Gw_RetryBtn_Pressed()
        {
            // A networked match cannot be restarted unilaterally - go back to the lobby instead.
            if (Hosting || Joining) { Gm_BackBtn_Pressed(); return; }
            music.Stop();
            Content = new Game_Window(setup);
        }

        void Gm_BackBtn_Pressed()
        {
            music.Stop();
            Net_Leave();
            Content = new Main_Menu();
        }

        void Gm_Settingbtn_Pressed()
        {
            Settings_Window sw = new Settings_Window(music);
            sw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            Window_Border.Child = sw;
        }

        void Gm_LoadBtn_Pressed()
        {
            Load_Window lw = new Load_Window(music);
            lw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            lw.ReCreateBtn_Pressed += Gm_LoadBtn_Pressed;
            Window_Border.Child = lw;
        }

        void Gm_Savebtn_Pressed()
        {
            Savegame_Window sw = new Savegame_Window();
            sw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            sw.Save_FileName += Sw_Save_FileName;
            sw.ReCreateBtn_Pressed += Gm_Savebtn_Pressed;
            Window_Border.Child = sw;
        }

        void Sw_Save_FileName(string filename)
        {
            new Game_State(this).Save(filename);
            Window_Border.Child = null;
        }

        void Sw_BackBtn_Pressed() { Window_Border.Child = null; }

        // ================= audio =================

        void MusicP_Init()
        {
            music.Open(new Uri(Game_Paths.Sound("MM_music.mp3")));
            music.Volume = set.Music / 100;
            music.Position = TimeSpan.Zero;
            music.MediaEnded += (s, e) => MusicP_Init();
            music.Play();
        }

        void Sound_CardPlaced()
        {
            MediaPlayer mp = new MediaPlayer();
            mp.Open(new Uri(Game_Paths.Sound("Card_Placed.mp3")));
            mp.Volume = set.Sound / 100;
            mp.Play();
        }

        // ================= save / load =================

        internal Game_Setup Setup => setup;
        internal List<Player> Players => players;
        internal List<Card> Deck => deck;
        internal List<Card> Discard => discard;
        internal List<Attack> Table => table;
        internal Card TrumpCard => trumpCard;
        internal int AttackerSeat { get => attackerSeat; set => attackerSeat = value; }
        internal int DefenderSeat { get => defenderSeat; set => defenderSeat = value; }
        internal int Score { get => score; set => score = value; }
        internal int TurnNo { get => turnNo; set => turnNo = value; }
        internal bool TrumpTaken { get => trumpTaken; set => trumpTaken = value; }

        void Load_Game(string fileName)
        {
            Game_State state = Game_State.Load(fileName);
            if (state == null)
            {
                Content = new Main_Menu();
                return;
            }

            setup = state.Setup;
            ai = new Fool_Ai(setup.Level, rng);
            modeTag.Text = setup.DeckSize + " CARDS  ·  " + setup.PlayerCount + "P  ·  "
                         + Game_Setup.Name(setup.Level);

            state.ApplyTo(this);
            Seat_Layout();

            trump = trumpCard.Suit;
            TrumpImg.Source = trumpCard.Img.Source;
            Card_Fx.Breathe(TrumpImg, Accent(), 0.3, 0.8);

            foreach (Player p in players)
                foreach (Card c in p.Hand)
                    c.Card_Select += Card_Clicked;
            foreach (Attack a in table)
            {
                a.Card.Card_Select += Card_Clicked;
                if (a.Answer != null) a.Answer.Card_Select += Card_Clicked;
            }

            Render_All_Hands();
            Render_Table();
            Update_Counts();

            After(0.2, () =>
            {
                if (Unanswered() > 0) Begin_Defend();
                else Begin_Attack();
            });
        }
    }
}
