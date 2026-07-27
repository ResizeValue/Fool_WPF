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

        public Game_Window() : this(new Game_Setup()) { }

        internal Game_Window(Game_Setup config)
        {
            InitializeComponent();
            setup = config ?? new Game_Setup();
            ai = new Fool_Ai(setup.Level, rng);
            Loaded += (s, e) => Start_New();
            MusicP_Init();
        }

        public Game_Window(string fileName)
        {
            InitializeComponent();
            Loaded += (s, e) => Load_Game(fileName);
            MusicP_Init();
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
            players.Add(new Player(0, true, "YOU"));
            string[] names = { "BOT-A", "BOT-B", "BOT-C" };
            for (int i = 1; i < setup.PlayerCount; i++)
                players.Add(new Player(i, false, names[i - 1]));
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

        /// <summary>Assign each opponent a canvas and nameplate based on how many are playing.</summary>
        void Seat_Layout()
        {
            players[0].Field = HandField;

            Canvas[] fields;
            Border[] tags;
            switch (players.Count)
            {
                case 3: fields = new[] { SeatL, SeatR }; tags = new[] { TagL, TagR }; break;
                case 4: fields = new[] { SeatL, SeatT, SeatR }; tags = new[] { TagL, TagT, TagR }; break;
                default: fields = new[] { SeatT }; tags = new[] { TagT }; break;
            }

            TagL.Visibility = TagT.Visibility = TagR.Visibility = Visibility.Collapsed;

            for (int i = 1; i < players.Count; i++)
            {
                players[i].Field = fields[i - 1];
                tags[i - 1].Visibility = Visibility.Visible;
                Name_Of(tags[i - 1]).Text = players[i].Name;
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
            int pending = 0;

            foreach (Player p in order)
            {
                while (p.Hand.Count < 6 && deck.Count > 0)
                {
                    Card c = deck[0];
                    deck.RemoveAt(0);
                    if (c == trumpCard) trumpTaken = true;
                    p.Hand.Add(c);
                    pending++;
                }
            }

            Update_Counts();
            Render_All_Hands();

            // one short beat so the deal reads as a deal rather than an instant snap
            After(pending > 0 ? 0.32 : 0.05, done);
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

            if (p.IsHuman) p.Hand.Sort();

            bool side = p.Field == SeatL || p.Field == SeatR;
            double scale = p.IsHuman ? 1.0 : 0.6;
            double w = CardW * scale, h = CardH * scale;
            double fieldW = p.Field.ActualWidth > 0 ? p.Field.ActualWidth : 180;

            for (int i = 0; i < p.Hand.Count; i++)
            {
                Card c = p.Hand[i];

                if (p.IsHuman)
                {
                    c.Show_Image();
                    c.Use = true;
                    c.Style = (Style)FindResource(
                        selected.Contains(c) ? "BorderStyleChoose" : "BorderStyleHand");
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
                    // on the left and the trump slot on the right.
                    double step = Math.Min(34, (260 - h) / Math.Max(1, p.Hand.Count - 1));
                    x = fieldW / 2 - w / 2 + bow * 10;
                    y = 34 + step * i;
                    tilt = bow * 7;
                }
                else if (p.IsHuman)
                {
                    // Keep the fan clear of the action button parked on the right.
                    double avail = Math.Max(fieldW - 430, 460);
                    double step = Math.Min(88, (avail - w) / Math.Max(1, p.Hand.Count - 1));
                    double total = w + step * (p.Hand.Count - 1);
                    x = (fieldW - 300) / 2 - total / 2 + step * i;
                    y = 34 + bow * bow * 26;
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
            dcount_tb.Text = (deck.Count).ToString();
            hcount_tb.Text = players.Count > 0 ? players[0].Hand.Count.ToString() : "0";
            score_tb.Text = score.ToString();

            deckImg.Visibility = deck.Count > 1 ? Visibility.Visible : Visibility.Hidden;
            TrumpImg.Visibility = trumpTaken ? Visibility.Hidden : Visibility.Visible;
            hang_Img.Visibility = discard.Count > 0 ? Visibility.Visible : Visibility.Hidden;

            for (int i = 1; i < players.Count; i++)
            {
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
            c.Style = (Style)FindResource("BorderStandartStyle");
            c.Bord.RenderTransformOrigin = new Point(0.5, 0.5);
            c.Bord.RenderTransform = new RotateTransform(angle);
            Panel.SetZIndex(c.Bord, z);
            if (c.Bord.Parent is Panel old) old.Children.Remove(c.Bord);
            TableField.Children.Add(c.Bord);
            Canvas.SetLeft(c.Bord, x);
            Canvas.SetTop(c.Bord, y);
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

            if (attackerSeat == 0) Prompt("PLAY A CARD");
            else After(Think(), Ai_Attack);
        }

        double Think() => 0.5 + rng.NextDouble() * (setup.Level == Difficulty.Easy ? 0.9 : 0.6);

        void Prompt(string s)
        {
            endBnt_tb.Text = s;
            actBtn.IsEnabled = attackerSeat == 0 || defenderSeat == 0;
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
            p.Hand.Remove(c);
            Attack a = new Attack(c, table.Count);
            table.Add(a);

            c.Show_Image();
            c.Use = true;
            Render_Hand(p);
            Render_Table();
            Update_Counts();

            Card_Fx.Impact(FxField, Centre_Of(c, FxField), c.isTrump(trump) ? Accent() : Cyan(), 0.7);
            Sound_CardPlaced();

            if (p.IsHuman)
            {
                score += 10 * (c.Index + 1);
                Card_Fx.FloatText(FxField, Centre_Of(c, FxField), "+" + (10 * (c.Index + 1)), Accent(), 17);
                Update_Counts();
            }

            After(0.24, done);
        }

        void Begin_Defend()
        {
            if (Unanswered() == 0) { Attack_Continue(); return; }

            phase = Phase.Defend;
            Update_Counts();

            if (defenderSeat == 0)
            {
                Prompt("BEAT IT  ·  OR TAKE");
            }
            else
            {
                After(Think(), Ai_Defend);
            }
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
            p.Hand.Remove(answer);
            a.Answer = answer;
            answer.Show_Image();

            Render_Hand(p);
            Render_Table();
            Update_Counts();

            Point at = Centre_Of(answer, FxField);
            Card_Fx.Impact(FxField, at, answer.isTrump(trump) ? Accent() : Ok(),
                           answer.Suit == Card_Suit.Joker ? 1.5 : 1.0);
            Sound_CardPlaced();

            if (p.IsHuman)
            {
                score += 101;
                Card_Fx.FloatText(FxField, at, "+101", Ok(), 19);
                Update_Counts();
            }

            After(0.26, done);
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

            if (next == 0)
            {
                attackerSeat = 0;
                Prompt("THROW IN  ·  OR DONE");
            }
            else
            {
                attackerSeat = next;
                After(Think(), Ai_Attack);
            }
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
            humanTook = defenderSeat == 0;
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

            if (defenderTook)
            {
                foreach (Card c in pile)
                {
                    c.Use = false;
                    def.Hand.Add(c);
                }
                Card_Fx.Impact(FxField, where, Bad(), 1.6);
                Card_Fx.FloatText(FxField, where, def.Name + " TAKES " + pile.Count, Bad(), 21);
            }
            else
            {
                discard.AddRange(pile);
                Card_Fx.Impact(FxField, where, Ok(), 1.6);
                Card_Fx.FloatText(FxField, where, "BEATEN", Ok(), 21);
                if (defenderSeat != 0) score += 25;
            }

            table.Clear();
            TableField.Children.Clear();
            Render_All_Hands();
            Render_Table();

            After(0.55, () =>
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

            // defending: pick a hand card, then click the attack it should beat
            if (defenderSeat == 0 && phase == Phase.Defend)
            {
                if (players[0].Hand.Contains(c))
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
                        selected.Clear();
                        Beat(players[0], target, answer, Begin_Defend);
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
            if (attackerSeat == 0 && phase == Phase.Attack && players[0].Hand.Contains(c))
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
            Render_Hand(players[0]);
        }

        /// <summary>Colour the table so it is obvious what the selected card can answer.</summary>
        void Highlight()
        {
            foreach (Attack a in table)
            {
                if (a.Beaten) continue;
                if (defenderSeat == 0 && selected.Count == 1)
                    a.Card.Set_Color(Fool_Ai.Beats(selected[0], a.Card, trump)
                        ? Theme_Colors.CanBeat : Theme_Colors.CannotBeat);
                else
                    a.Card.Set_Color(Theme_Colors.OnTable);
            }
        }

        void Table_Clicked(object sender, MouseButtonEventArgs e)
        {
            if (attackerSeat != 0 || phase != Phase.Attack || selected.Count == 0) return;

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
            selected.Clear();
            Play_Sequence(play, 0);
        }

        void Play_Sequence(List<Card> cards, int i)
        {
            if (i >= cards.Count) { Begin_Defend(); return; }
            Play_Attack(players[0], cards[i], () => Play_Sequence(cards, i + 1));
        }

        bool Rank_On_Table(int rank)
        {
            return table.Any(a => a.Card.Index == rank || (a.Answer != null && a.Answer.Index == rank));
        }

        /// <summary>The one big button: play, throw in, finish the attack, or take.</summary>
        void Act_Clicked(object sender, RoutedEventArgs e)
        {
            if (phase == Phase.Defend && defenderSeat == 0)
            {
                Take_Table();
                return;
            }

            if (phase == Phase.Attack && attackerSeat == 0)
            {
                if (selected.Count > 0) { Table_Clicked(null, null); return; }
                if (table.Count == 0) { Card_Fx.Refuse(actBtn); return; }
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

        void Gw_RetryBtn_Pressed() { music.Stop(); Content = new Game_Window(setup); }
        void Gm_BackBtn_Pressed() { music.Stop(); Content = new Main_Menu(); }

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
