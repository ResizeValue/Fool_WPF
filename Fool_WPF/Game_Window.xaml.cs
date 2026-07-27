using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Xml;

namespace Fool_WPF
{
    /// <summary>
    /// Логика взаимодействия для Game_Window.xaml
    /// </summary>
    public partial class Game_Window : UserControl
    {
        const double Card_Height = 150; // matches Card.SetStandartSettings and the BorderStyleHand style

        MediaPlayer music = new MediaPlayer();
        Settings set = new Settings();

        List<Card> deck;
        List<Card> hand;
        List<Card> Enem_hand;
        List<Card> temp_enemyHand;
        List<Card> hang;

        List<Card> table;
        List<Card> temp_table;

        Card Trump;
        List<Card> curCards;
        int trump;
        int activeCards = 0;
        int cnt = 0;
        int curTurn = 1;
        int score = 0;

        bool player;
        bool showDeck = true;
        bool showTrump = true;
        bool throwsUp = false;
        bool first_Turn = true;
        bool choose = false;
        bool take = false;
        bool turn = true;
        bool tempturn = true;
        public Game_Window() // new game constructor
        {
            InitializeComponent();
            init_Start();
            MusicP_Init();
            Start_Animation();
        }
        public Game_Window(string fileName) // load constructor
        {
            InitializeComponent();
            Load_Game(fileName);
            MusicP_Init();
            GameContinue();
        }
        private void MusicP_Init() // music player
        {
            music.Open(new Uri(Game_Paths.Sound("MM_music.mp3")));
            music.Volume = set.Music / 100;
            music.Position = new TimeSpan(0, 0, 0);
            music.MediaEnded += Music_MediaEnded;
            music.Play();
        }
        private void Music_MediaEnded(object sender, EventArgs e)
        {
            MusicP_Init();
        }
        private void init_Start() // initialization of lists
        {
            deck = new List<Card>();
            hang = new List<Card>();
            hand = new List<Card>();
            table = new List<Card>();
            Enem_hand = new List<Card>();
            temp_enemyHand = new List<Card>();
            temp_table = new List<Card>();
            curCards = new List<Card>();
            endBnt_tb.Text = "Waiting...";
            init_Deck();
        }
        private int End_Game() // end of game handler
        {
            if (deck.Count == 0 && hand.Count == 0 && Enem_hand.Count == 0) // draw
                return 3;
            else if (deck.Count == 0 && Enem_hand.Count == 0) // loss
                return 2;
            else if (deck.Count == 0 && hand.Count == 0) // win
                return 1;

            return 0;
        }
        private void GameContinue() // game continue after load
        {
            hand.Sort();
            foreach (var item in hand)
            {
                item.Card_Select += MainWindow_Card_Select;
                item.Style = FindResource("BorderStyleHand") as Style;
                item.Use = true;
            }
            foreach (var item in Enem_hand)
            {
                item.Card_Select += MainWindow_Card_Select;
                item.set_BackImage();
            }

            foreach (var item in table)
            {
                Table.Children.Add(item.Bord);
                item.Card_Select += MainWindow_Card_Select;
            }
            foreach (var item in temp_table)
            {
                if (!table.Contains(item))
                {
                    Panel.SetZIndex(item.Bord, 101);
                    Table.Children.Add(item.Bord);
                    item.Card_Select += MainWindow_Card_Select;
                }
            }
            Print_Hand(hand, My_Hand, My_Hand.Height - Card_Height - 20);
            Print_Hand(Enem_hand, Enemy_Hand, 20);

        }
        private void Start_Animation() // first distribution
        {
            Random rand = new Random();
            int ind = rand.Next(0, deck.Count); // upper bound is exclusive - deck.Count - 1 never dealt the last card
            if (cnt % 2 != 1)
            {
                deck[ind].Use = true;
                deck[ind].Style = FindResource("BorderStyleHand") as Style;
                hand.Add(deck[ind]);
                hcount_tb.Text = hand.Count.ToString();
            }
            else
            {
                deck[ind].Bord.Style = null;
                Enem_hand.Add(deck[ind]);
                ecount_tb.Text = Enem_hand.Count.ToString();
            }
            deck[ind].set_BackImage();
            SystemField.Children.Add(deck[ind].Bord);
            FormDeck_Animation(deck[ind].Bord, cnt % 2 == 1 ? false : true);
            deck[ind].Card_Select += MainWindow_Card_Select;
            Play_Card_Sound();
            deck.RemoveAt(ind);
            dcount_tb.Text = (deck.Count + (TrumpImg.Visibility == Visibility.Visible ? 1 : 0)).ToString();
            cnt++;
        }
        private void Play_Card_Sound() // card sended on table sound
        {
            MediaPlayer mp_card = new MediaPlayer();
            mp_card.Open(new Uri(Game_Paths.Sound("Card_Placed.mp3")));
            mp_card.Volume = set.Sound / 100;
            mp_card.Position = new TimeSpan(0, 0, 0);
            mp_card.SpeedRatio = 0.5;
            mp_card.Play();
        }
        private void New_Turn() // initialization of new turn
        {
            if (turn)
            {
                endBnt_tb.Text = "Your turn!";
                take = false;
            }
            hand.Sort();
            Print_Hand(hand, My_Hand, My_Hand.Height - Card_Height - 20);
            Print_Hand(Enem_hand, Enemy_Hand, 20);
            if (!turn)
            {
                AI_Turn();
                endBnt_tb.Text = "Take the cards";
            }
        }
        private void AI_React() // handler AI react on player turn
        {
            foreach (var card in table)
            {
                if (!temp_table.Contains(card))
                {
                    Can_Beat(Enem_hand, card);
                }
            }
            if (activeCards == 0)
            {
                endBnt_tb.Text = "End the turn";
            }
            else
            {
                take = true;
                endBnt_tb.Text = "Enemy taking the cards";
            }
            throwsUp = true;
        }
        private void AI_Turn()
        {
            if (Enem_hand.Count == 0) // nothing to attack with - the end-of-game check will pick this up
                return;
            take = true;
            Card card = Min(Enem_hand);
            card.Use = true;
            curCards.Add(card);
            Turn(Enemy_Hand);
        } // handler AI turn on
        private bool AI_ThrowsUp() // AI throws on table handler
        {
            foreach (var enemy_Card in Enem_hand)
            {
                foreach (var table_Card in temp_table)
                {
                    if (enemy_Card.Index == table_Card.Index && !enemy_Card.isTrump(trump))
                    {
                        enemy_Card.Use = true;
                        curCards.Add(enemy_Card);
                        Turn(Enemy_Hand);
                        return true;
                    }
                }
            }
            endBnt_tb.Text = "End turn";
            return false;
        }
        private bool Contains_SameIndex(int index) // check for contain index on active table
        {
            foreach (var table_Card in temp_table)
            {
                if (index == table_Card.Index)
                {
                    return true;
                }
            }
            foreach (var table_Card in table)
            {
                if (index == table_Card.Index)
                {
                    return true;
                }
            }
            return false;
        }
        private void GetMin_Beat(List<Card> lst, Card card)
        {
            Card min = Min(lst);
            activeCards -= 1;
            BeatCard_OnTable(min, card);
        }
        private bool Can_Beat(List<Card> lst, Card card) // AI trying to find best way to beat cards on table
        {
            List<Card> variants = new List<Card>();
            if (!card.isTrump(trump))
            {
                List<Card> SpecVariants = new List<Card>();
                for (int i = 0; i < Enem_hand.Count; i++)
                {
                    if (Enem_hand[i].Index > card.Index && Enem_hand[i].Suit == card.Suit)
                    {
                        variants.Add(Enem_hand[i]);
                    }
                    if (Enem_hand[i].isTrump(trump))
                    {
                        SpecVariants.Add(Enem_hand[i]);
                    }
                }
                if (variants.Count > 0)
                {
                    GetMin_Beat(variants, card);
                    return true;
                }
                else
                {
                    if (SpecVariants.Count > 0)
                    {
                        GetMin_Beat(SpecVariants, card);
                        return true;
                    }
                }
            }
            else
            {
                for (int i = 0; i < Enem_hand.Count; i++)
                {
                    if (Enem_hand[i].Index > card.Index && Enem_hand[i].Suit == card.Suit)
                    {
                        variants.Add(Enem_hand[i]);
                    }
                }
                if (variants.Count > 0)
                {
                    GetMin_Beat(variants, card);
                    return true;
                }
            }
            return false;
        }
        private void BeatCard_OnTable(Card strike, Card beat) // handler of beating card on table
        {
            strike.Show_Image();
            temp_table.Add(beat);
            Grid.SetColumn(strike.Bord, Grid.GetColumn(beat.Bord));
            Grid.SetRow(strike.Bord, 1);
            Panel.SetZIndex(strike.Bord, 1000);
            strike.Bord.Margin = new Thickness(35, 0, 0, 25);
            temp_table.Add(strike);
            temp_enemyHand.Add(strike);
            if (turn)
            {
                Enem_hand.Remove(strike);
                Enemy_Hand.Children.Remove(strike.Bord);
                FromHandToCard_Animation(strike.Bord, beat.Bord, false);
            }
            else
            {
                hand.Remove(strike);
                My_Hand.Children.Remove(strike.Bord);
            }
            hcount_tb.Text = hand.Count.ToString();
            ecount_tb.Text = Enem_hand.Count.ToString();
        }
        private Card Min(List<Card> variants) // return card with minimal index
        {
            int min = 0;
            for (int i = 0; i < variants.Count; i++)
            {
                if (variants[i].Index < variants[min].Index)
                    min = i;
            }
            return variants[min];
        }
        private void init_Deck() // initialization of deck
        {
            for (int i = 0; i < 9; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    Image img = new Image();
                    img.Source = Card_Images.Face(i, j);
                    Card card = new Card(i, j, img);
                    deck.Add(card);
                }
            }
            Random rand = new Random();
            int index = rand.Next(0, deck.Count); // upper bound is exclusive - the last card could never become trump
            Trump = deck[index];
            deck.Remove(Trump);
            trump = Trump.Suit;
            TrumpImg.Source = Trump.Img.Source;
            dcount_tb.Text = (deck.Count + (TrumpImg.Visibility == Visibility.Visible ? 1 : 0)).ToString();
        }
        private void Distribution() // fill players hands with cards
        {
            endBnt_tb.Text = "Waiting...";
            if (turn)
            {
                player = false;
                Player_GetCards(false);
            }
            else
            {
                player = true;
                Player_GetCards(true);
            }
        }
        public void CheckForDeck() // graphic deck handler
        {
            if (deck.Count == 0)
            {
                if (showDeck)
                {
                    deckImg.Visibility = Visibility.Hidden;
                    showDeck = false;
                    deck.Add(Trump);
                }
                else
                {
                    TrumpImg.Visibility = Visibility.Hidden;
                    showTrump = false;
                    deck.Remove(Trump);
                }
            }
        }
        private bool Player_GetCards(bool player) // fill player hand with cards
        {
            if (hand.Count > 5 && Enem_hand.Count > 5)
            {
                SystemField.Children.Clear();
                New_Turn();
                return true;
            }
            if (deck.Count < 1)
            {
                SystemField.Children.Clear();
                New_Turn();
                return true;
            }
            Random rand = new Random();
            if ((player == true ? hand.Count : Enem_hand.Count) < 6)
            {
                int ind = rand.Next(0, deck.Count); // upper bound is exclusive - the last card of the deck was never drawn
                if (player)
                {
                    deck[ind].Use = true;
                    deck[ind].Style = FindResource("BorderStyleHand") as Style;
                    deck[ind].Show_Image();
                    hand.Add(deck[ind]);
                    hcount_tb.Text = hand.Count.ToString();
                }
                else
                {
                    deck[ind].Bord.Style = null;
                    Enem_hand.Add(deck[ind]);
                    ecount_tb.Text = Enem_hand.Count.ToString();
                }
                deck[ind].set_BackImage();
                deck[ind].Card_Select += MainWindow_Card_Select;
                SystemField.Children.Add(deck[ind].Bord);
                FormDeck_Animation(deck[ind].Bord, player);
                Play_Card_Sound();
                deck.RemoveAt(ind);
                CheckForDeck();
                dcount_tb.Text = (deck.Count + (showDeck && showTrump ? 1 : 0)).ToString();
            }
            else
            {
                this.player = !player;
                Player_GetCards(this.player);
            }
            return false;
        }
        private bool Can_Beat(Card strike, Card beaten) // handler of value between two cards
        {
            if (beaten.isTrump(trump))
            {
                if (strike.isTrump(trump) && strike.Index > beaten.Index)
                    return true;
            }
            else
            {
                if (strike.isTrump(trump))
                    return true;
                if (strike.Index > beaten.Index && strike.Suit == beaten.Suit)
                    return true;
            }
            return false;
        }
        private void SetColorsToBorders() // defines color on card's border on table
        {
            foreach (var item in table)
            {
                if (!temp_table.Contains(item))
                {
                    if (Can_Beat(curCards[0], item))
                        item.Set_Color(Theme_Colors.CanBeat);
                    else
                        item.Set_Color(Theme_Colors.CannotBeat);
                }
            }
        }
        private void MainWindow_Card_Select(object card) // handler of card selected
        {
            if (!turn)
            {
                if (table.Contains((Card)card) && curCards.Count != 0 && tempturn)
                {
                    if (Can_Beat(curCards[0], (Card)card))
                    {
                        BeatCard_OnTable(curCards[0], (Card)card);
                        curCards[0].Bord.BeginStoryboard(FindResource("Back_Animation") as Storyboard);
                        curCards[0].Bord.Style = FindResource("BorderStandartStyle") as Style;
                        FromHandToCard_Animation(curCards[0].Bord, ((Card)card).Bord, true);
                        score += 101;
                        ((Card)card).Remove_Table_Animations();
                        ((Card)card).Play_BackAnimation();
                        tempturn = false;
                    }
                }
            }
            if (tempturn)
            {
                if (!curCards.Contains((Card)card))
                {
                    if (curCards.Count < 1)
                    {
                        curCards.Add((Card)card);
                        ((Card)card).Style = FindResource("BorderStyleChoose") as Style;
                        choose = true;
                        if (!turn)
                            SetColorsToBorders();
                    }
                    else if (curCards[0].Index == ((Card)card).Index && turn)
                    {
                        curCards.Add((Card)card);
                        ((Card)card).Style = FindResource("BorderStyleChoose") as Style;
                    }
                    else
                    {
                        foreach (Card item in curCards)
                        {
                            item.Bord.BeginStoryboard(FindResource("Back_Animation") as Storyboard);
                            item.Style = FindResource("BorderStyleHand") as Style;

                        }
                        ((Card)card).Style = FindResource("BorderStyleChoose") as Style;
                        curCards.Clear();
                        curCards.Add((Card)card);
                    }
                }
                else
                {
                    curCards.Remove((Card)card);
                    ((Card)card).Style = FindResource("BorderStyleHand") as Style;
                    if (curCards.Count < 1)
                        choose = false;
                }
            }
        }
        private void FormDeck_Animation(Border card, bool flag) // animation for card
        {
            double p1 = this.ActualWidth;
            double p2 = this.ActualHeight;

            DoubleAnimation dx = new DoubleAnimation(p1 - 150, p1 / 2, TimeSpan.FromSeconds(0.3));
            DoubleAnimation dy = new DoubleAnimation(p2 / 2 - 100, flag == true ? p2 - 170 : 0 + 20, TimeSpan.FromSeconds(0.3));
            DoubleAnimation dz = new DoubleAnimation(90, 360, TimeSpan.FromSeconds(0.3));
            dx.Completed += Dx_Completed;
            RotateTransform rot = new RotateTransform();

            card.RenderTransform = rot;
            card.RenderTransformOrigin = new Point(0.5, 0.5);

            rot.BeginAnimation(RotateTransform.AngleProperty, dz);
            card.BeginAnimation(Canvas.LeftProperty, dx);
            card.BeginAnimation(Canvas.TopProperty, dy);
        }
        private void FromHand_Animation(Border card, bool flag) // animation for card
        {
            double end_p = (Table.ColumnDefinitions[0].ActualWidth-50) * table.Count;
            Panel.SetZIndex(card, 1000);
            DoubleAnimation dxy = new DoubleAnimation(this.ActualWidth/2 - 75, end_p, TimeSpan.FromSeconds(0.3));
            DoubleAnimation dy = new DoubleAnimation(flag ? this.ActualHeight - 170 : 20, this.ActualHeight / 2-100, TimeSpan.FromSeconds(0.3));
            dxy.Completed += Dxy_Completed;

            card.BeginAnimation(Canvas.LeftProperty, dxy);
            card.BeginAnimation(Canvas.TopProperty, dy);
        }
        private void FromTableToHand_Animation(Border card, bool flag) // animation for card
        {
            Table.Children.Remove(card);
            SystemField.Children.Add(card);
            double end_p = (Table.ColumnDefinitions[0].ActualWidth - 50) * (Grid.GetColumn(card)+1);
            DoubleAnimation dxy = new DoubleAnimation(end_p, this.ActualWidth / 2 - 75, TimeSpan.FromSeconds(0.3));
            DoubleAnimation dy = new DoubleAnimation(this.ActualHeight / 2 - 100, flag ? this.ActualHeight - 170 : 20, TimeSpan.FromSeconds(0.3));

            card.BeginAnimation(Canvas.LeftProperty, dxy);
            card.BeginAnimation(Canvas.TopProperty, dy);
        }
        private void FromTableToHang_Animation(Border card) // animation for card
        {
            Table.Children.Remove(card);
            SystemField.Children.Add(card);
            double end_p = (Table.ColumnDefinitions[0].ActualWidth - 50) * (Grid.GetColumn(card) + 1);
            DoubleAnimation dxy = new DoubleAnimation(end_p, 0, TimeSpan.FromSeconds(0.3));
            DoubleAnimation dy = new DoubleAnimation(this.ActualHeight / 2, this.ActualHeight / 2-75, TimeSpan.FromSeconds(0.3));

            card.BeginAnimation(Canvas.LeftProperty, dxy);
            card.BeginAnimation(Canvas.TopProperty, dy);
        }
        private void FromHandToCard_Animation(Border card, Border beaten, bool flag) // animation for card
        {
            SystemField.Children.Add(card);
            double end_p = (Table.ColumnDefinitions[0].ActualWidth - 50) * (Grid.GetColumn(beaten) + 1);
            DoubleAnimation dx_ToCard = new DoubleAnimation(this.ActualWidth/2-75, end_p, TimeSpan.FromSeconds(0.3));
            DoubleAnimation dy = new DoubleAnimation(flag ? this.ActualHeight - 170 : 20, this.ActualHeight / 2 - 100, TimeSpan.FromSeconds(0.3));
            dx_ToCard.Completed += Dx_ToCard_Completed;

            card.BeginAnimation(Canvas.LeftProperty, dx_ToCard);
            card.BeginAnimation(Canvas.TopProperty, dy);
        }
        private void Dx_ToCard_Completed(object sender, EventArgs e)
        {
            SystemField.Children.Clear();
            if (!turn)
            {
                Table.Children.Add(curCards[0].Bord);
                curCards.Clear();
                Sound_CardPlaced();
                choose = false;
                if (table.Count < 7 && hand.Count > 0)
                {
                    if (!AI_ThrowsUp())
                    {
                        endBnt_tb.Text = "End turn";
                        take = false;
                    }
                }
                else
                {
                    endBnt_tb.Text = "End turn";
                    take = false;
                }
            }
            else
            {
                Play_Card_Sound();
                foreach (var item in temp_enemyHand)
                {
                    Table.Children.Add(item.Bord);
                }

                temp_enemyHand.Clear();
            }
            tempturn = true;
        }
        private void Dxy_Completed(object sender, EventArgs e)
        {
            SystemField.Children.Clear();
            foreach (var curCard in curCards)
            {
                Table.Children.Add(curCard.Bord);
                Panel.SetZIndex(curCard.Bord, 98);
            }
            Sound_CardPlaced();
            curCards.Clear();
        }
        private void Dx_Completed(object sender, EventArgs e)
        {
            if (first_Turn)
            {
                if (cnt < 12)
                    Start_Animation();
                else
                {
                    first_Turn = false;
                    SystemField.Children.Clear();
                    New_Turn();
                }
            }
            else
            {
                Player_GetCards(player);
            }
        }
        private void Print_Hand(List<Card> lst, Canvas field, double height) // show cards in player hand
        {
            field.Children.Clear();
            int x = 0;
            if (lst.Count < 10)
            {
                for (int i = 0; i < lst.Count; i++)
                {
                    if (lst == hand)
                    {
                        lst[i].Show_Image();
                    }
                    lst[i].SetLocation(field.Width / 2 - (40 * lst.Count) + x, height, field);
                    x += 80;
                }
            }
            else if (lst.Count < 15)
            {
                for (int i = 0; i < lst.Count; i++)
                {
                    lst[i].SetLocation(field.Width / 2 - (30 * lst.Count) + x, height, field);
                    x += 55;
                }
            }
            else
            {
                for (int i = 0; i < lst.Count; i++)
                {
                    lst[i].SetLocation(field.Width / 2 - (20 * lst.Count) + x, height, field);
                    x += 35;
                }
            }
        }
        private void Img_Table_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) // player turn (sending card of table)
        {
            if (turn)
            {
                if (!throwsUp)
                {
                    if (choose && curCards.Count + table.Count < 7 && Enem_hand.Count >= curCards.Count && tempturn)
                    {
                        activeCards = curCards.Count;
                        Turn(My_Hand);
                        Init_AI_React();
                        choose = false;
                    }
                }
                else
                {
                    if (choose && curCards.Count + table.Count < 7 && Enem_hand.Count >= curCards.Count && Contains_SameIndex(curCards[0].Index) && tempturn)
                    {
                        activeCards = curCards.Count;
                        Turn(My_Hand);
                        if (!take)
                        {
                            Init_AI_React();
                        }
                        choose = false;
                    }
                }
            }
        }
        private void Init_AI_React() // "AI thinking" handler
        {
            DispatcherTimer dt = new DispatcherTimer();
            Random rand = new Random();
            dt.Interval = TimeSpan.FromSeconds(rand.Next(1, 3));
            dt.Tick += Dt_Tick;
            dt.Start();
        }
        private void Dt_Tick(object sender, EventArgs e)
        {
            ((DispatcherTimer)sender).Stop();
            AI_React();
            tempturn = true;
        }
        private void Turn(Canvas fieldCanvas) // player sending card on table
        {
            foreach (Card curCard in curCards)
            {
                curCard.Show_Image();
                curCard.Style = FindResource("BorderStandartStyle") as Style;
                table.Add(curCard);
                double p1 = Canvas.GetLeft(curCard.Bord);
                fieldCanvas.Children.Remove(curCard.Bord);
                SystemField.Children.Add(curCard.Bord);
                if (turn)
                {
                    curCard.Bord.BeginStoryboard(FindResource("Back_Animation") as Storyboard);
                    score += 10 * curCard.Index;
                    curCard.Use = false;
                    hand.Remove(curCard);
                    FromHand_Animation(curCard.Bord, true);
                    tempturn = false;
                }
                else
                {
                    Enem_hand.Remove(curCard);
                    curCard.Add_Table_Animations();
                    FromHand_Animation(curCard.Bord, false);
                }
                Grid.SetRow(curCard.Bord, 1);
                if (table.Count > 0)
                {
                    Grid.SetColumn(curCard.Bord, table.Count - 1);
                }
                else
                {
                    Grid.SetColumn(curCard.Bord, 0);
                }
            }
            hcount_tb.Text = hand.Count.ToString();
            ecount_tb.Text = Enem_hand.Count.ToString();
        }
        private void Sound_CardPlaced() // card sound
        {
            MediaPlayer mp_turn = new MediaPlayer();
            mp_turn.Open(new Uri(Game_Paths.Sound("Card_Placed.mp3")));
            mp_turn.Volume = set.Sound / 100;
            mp_turn.Play();
        }
        private void ClearTable() // Clearing table after turn
        {
            Table.Children.Clear();
            table.Clear();
            temp_enemyHand.Clear();
            temp_table.Clear();
            throwsUp = false;
            curCards.Clear();
            activeCards = 0;
        }
        private void Back_ToHand(Card card) // set settings to card
        {
            card.Play_BackAnimation();
            card.Bord.Margin = new Thickness(0);
            card.Remove_Table_Animations();
            
            if (!turn)
            {
                card.Style = FindResource("BorderStyleHand") as Style;
                card.Set_Color(Theme_Colors.Playable);
                card.Use = true;
            }
            else
            {
                card.Style = FindResource("BorderStandartStyle") as Style;
                card.Set_Color(Theme_Colors.OnTable);
                card.Use = false;
            }
            Panel.SetZIndex(card.Bord, 99);
        }
        private void End_Turn() // handler of end of turn
        {
            if (take)
            {
                if (!turn)
                {
                    foreach (var item in table)
                    {
                        Back_ToHand(item);
                        FromTableToHand_Animation(item.Bord, true);
                        hand.Add(item);
                    }
                    foreach (var item in temp_table)
                    {
                        if (!table.Contains(item))
                        {
                            Back_ToHand(item);
                            FromTableToHand_Animation(item.Bord, true);
                            hand.Add(item);
                        }
                    }
                    ClearTable();
                }
                else
                {
                    foreach (var item in table)
                    {
                        Back_ToHand(item);
                        FromTableToHand_Animation(item.Bord, false);
                        Enem_hand.Add(item);
                        item.set_BackImage();
                    }
                    foreach (var item in temp_table)
                    {
                        if (!table.Contains(item))
                        {
                            Enem_hand.Add(item);
                            FromTableToHand_Animation(item.Bord, false);
                            Back_ToHand(item);
                            item.set_BackImage();
                        }
                    }
                    ClearTable();
                }
            }
            else
            {
                foreach (var item in temp_table)
                {
                    FromTableToHang_Animation(item.Bord);
                    hang.Add(item);
                }
                ClearTable();
                turn = !turn;
                hcount_tb.Text = hand.Count.ToString();
                ecount_tb.Text = Enem_hand.Count.ToString();
                dcount_tb.Text = (deck.Count + (showDeck && showTrump ? 1 : 0)).ToString();
                hang_Img.Visibility = Visibility.Visible;
            }
            if (!CheckEnd())
            {
                curTurn++;
                Distribution();
            }
            
        }
        private bool CheckEnd()
        {
            int index = End_Game();
            if(index > 0)
            {
                Records_list rlst = new Records_list();
                rlst.AddRecord(score);
                rlst.Save();
                GameResult_Window gw = new GameResult_Window(index, score+curTurn*10);
                gw.BackBtn_Pressed += Gm_BackBtn_Pressed;
                gw.RetryBtn_Pressed += Gw_RetryBtn_Pressed;
                Window_Border.Child = gw;
                return true;
            }
            return false;
        }
        private void Gw_RetryBtn_Pressed() // "Retry" button handler
        {
            music.Stop();
            this.Content = new Game_Window();
        }
        private void Load_Game(string fileName) // creating new game and loading data from file
        {
            hang = new List<Card>();
            deck = new List<Card>();
            hand = new List<Card>();
            table = new List<Card>();
            Enem_hand = new List<Card>();
            temp_enemyHand = new List<Card>();
            temp_table = new List<Card>();
            curCards = new List<Card>();
            Trump = new Card(0, 0, new Image());
            string tmp = "";
            GameInfo gm = new GameInfo(deck, hand, Enem_hand, temp_enemyHand, table, temp_table, hang, Trump, ref activeCards, ref throwsUp, ref turn, ref take, curTurn, tmp, score, showDeck, showTrump);
            gm.LoadGame(fileName, out activeCards, out throwsUp, out turn, out take, out curTurn, out tmp, out score,out showDeck,out showTrump);
            trump = Trump.Suit;
            if(showTrump)
                TrumpImg.Source = Trump.Img.Source;
            if (!showDeck)
                deckImg.Source = null;
            endBnt_tb.Text = tmp;
            first_Turn = false;
            hcount_tb.Text = hand.Count.ToString();
            ecount_tb.Text = Enem_hand.Count.ToString();
            dcount_tb.Text = (deck.Count + (showDeck && showTrump ? 1 : 0)).ToString();
            if(hang.Count > 0)
                hang_Img.Visibility = Visibility.Visible;
        }
        private GameMenu_Window init_Menu() // initialization menu panel
        {
            GameMenu_Window gm = new GameMenu_Window();

            gm.RetryBtn_Pressed += Gw_RetryBtn_Pressed;
            gm.Savebtn_Pressed += Gm_Savebtn_Pressed;
            gm.LoadBtn_Pressed += Gm_LoadBtn_Pressed;
            gm.Settingbtn_Pressed += Gm_Settingbtn_Pressed;
            gm.BackBtn_Pressed += Gm_BackBtn_Pressed;
            return gm;
        }
        private void Gm_BackBtn_Pressed() // "Exit" button handler
        {
            music.Stop();
            this.Content = new Main_Menu();
        }
        private void Gm_Settingbtn_Pressed()// "Settings" button handler
        {
            Settings_Window sw = new Settings_Window(music);
            sw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            Window_Border.Child = sw;
        }
        private void Gm_LoadBtn_Pressed()// "Load" button handler
        {
            Load_Window lw = new Load_Window(music);
            lw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            lw.ReCreateBtn_Pressed += Gm_LoadBtn_Pressed;
            Window_Border.Child = lw;
        }
        private void Gm_Savebtn_Pressed()// "Save" button handler
        {
            Savegame_Window sw = new Savegame_Window();
            sw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            sw.Save_FileName += Sw_Save_FileName;
            sw.ReCreateBtn_Pressed += Gm_Savebtn_Pressed;
            Window_Border.Child = sw;
        }
        private void Sw_Save_FileName(string filename) // saving game data to file
        {
            GameInfo gm = new GameInfo(deck, hand, Enem_hand, temp_enemyHand, table, temp_table,hang, Trump, ref activeCards, ref throwsUp, ref turn, ref take, curTurn, endBnt_tb.Text, score,showDeck,showTrump);
            gm.SaveGame(filename);
            Window_Border.Child = null;
        }
        private void Sw_BackBtn_Pressed() // "Back" button handler
        {
            Window_Border.Child = null;
        }
        private void Border_MouseEnter(object sender, MouseEventArgs e) // menu panel enter animation
        {
            bord_Menu.Child = init_Menu();
            bord_Menu.Width = 200;
            bord_Menu.Margin = new Thickness(-180, 0, 0, 0);
            ThicknessAnimation da = new ThicknessAnimation(new Thickness(0), TimeSpan.FromSeconds(0.1));
            da.Completed += Da_Completed;
            bord_Menu.BeginAnimation(Grid.MarginProperty, da);
        }
        private void Da_Completed(object sender, EventArgs e)
        {
            bord_Menu.Margin = new Thickness(0);
        }
        private void Border_MouseLeave(object sender, MouseEventArgs e) // menu panel exit animation
        {
            ThicknessAnimation da = new ThicknessAnimation(new Thickness(-200,0,0,0), TimeSpan.FromSeconds(0.1));
            da.Completed += Da_Completed1;
            bord_Menu.BeginAnimation(Grid.MarginProperty, da);
            
        }
        private void Da_Completed1(object sender, EventArgs e)
        {
            bord_Menu.Width = 20;
            bord_Menu.BeginAnimation(Grid.MarginProperty, null);
            bord_Menu.Margin = new Thickness(0);
            bord_Menu.Child = null;
        }
        private void Border_MouseLeftButtonUp(object sender, RoutedEventArgs e) // end of turn button handler
        {
            if (turn && table.Count < 1)
            { }
            else
                End_Turn();
        }
    }
}
