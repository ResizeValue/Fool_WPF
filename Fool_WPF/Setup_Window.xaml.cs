using System;
using System.Windows;
using System.Windows.Controls;

namespace Fool_WPF
{
    public delegate void Setup_Confirmed(object setup);

    /// <summary>
    /// Логика взаимодействия для Setup_Window.xaml
    /// Sits between "Play" and the table so deck size, seat count and difficulty are chosen
    /// up front rather than being fixed at 36 cards / 2 players / one AI behaviour.
    /// </summary>
    public partial class Setup_Window : UserControl
    {
        public event BackBtn_Pressed BackBtn_Pressed;
        public event Setup_Confirmed Confirmed;

        readonly Game_Setup setup = new Game_Setup();

        public Setup_Window()
        {
            InitializeComponent();

            // seed from the stored settings so the panel opens on the player's usual choice
            Settings s = new Settings();
            setup.Level = Game_Setup.Parse(s.Difficulty);
            switch (setup.Level)
            {
                case Difficulty.Easy: dEasy.IsChecked = true; break;
                case Difficulty.Hard: dHard.IsChecked = true; break;
                case Difficulty.VeryHard: dVeryHard.IsChecked = true; break;
                default: dMedium.IsChecked = true; break;
            }

            Refresh();
        }

        void Deck_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            setup.DeckSize = deck54.IsChecked == true ? 54 : 36;
            Refresh();
        }

        void Players_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            setup.PlayerCount = p4.IsChecked == true ? 4 : p3.IsChecked == true ? 3 : 2;
            Refresh();
        }

        void Diff_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            setup.Level = dEasy.IsChecked == true ? Difficulty.Easy
                        : dHard.IsChecked == true ? Difficulty.Hard
                        : dVeryHard.IsChecked == true ? Difficulty.VeryHard
                        : Difficulty.Medium;
            Refresh();
        }

        void Refresh()
        {
            if (diffNote == null) return;

            diffNote.Text = Game_Setup.Blurb(setup.Level);

            deckNote.Text = setup.DeckSize == 54
                ? "Two jokers. A joker beats any card and nothing beats a joker."
                : "The classic short deck.";

            playerNote.Text = setup.PlayerCount == 2
                ? "Head to head."
                : "Everyone but the defender can throw cards in.";

            // 6 cards each has to come out of the deck with something left to draw from
            bool tooMany = setup.PlayerCount * 6 >= setup.DeckSize;
            Start_Btn.IsEnabled = !tooMany;
            if (tooMany)
                playerNote.Text = "Not enough cards for that many players.";
        }

        void start_Pressed(object sender, RoutedEventArgs e)
        {
            // remember the difficulty for next time
            Settings s = new Settings();
            s.Difficulty = Game_Setup.Store(setup.Level);
            s.SaveSettings();

            Confirmed?.Invoke(setup);
        }

        void close_Pressed(object sender, RoutedEventArgs e)
        {
            BackBtn_Pressed?.Invoke();
        }
    }
}
