using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Fool_WPF
{
    /// <summary>
    /// Логика взаимодействия для Main_Menu.xaml
    /// </summary>
    public partial class Main_Menu : UserControl
    {
        MediaPlayer mp = new MediaPlayer();
        Settings set = new Settings();
        public Main_Menu()
        {
            InitializeComponent();
            Settings set = new Settings();
            init_Music();
            if(set.Fullscreen)
            {
                Application.Current.MainWindow.WindowStyle = WindowStyle.None;
                Application.Current.MainWindow.WindowState = WindowState.Maximized;
                Application.Current.MainWindow.ResizeMode = ResizeMode.NoResize;
            }
        }
        private void init_Music()
        {
            mp.Open(new Uri(Game_Paths.Sound("Main.mp3")));
            mp.Volume = set.Music/100;
            mp.Balance = 0;
            mp.Position = new TimeSpan(0, 0, 0);
            mp.MediaEnded += Mp_MediaEnded;
            mp.Play();
        }

        private void Mp_MediaEnded(object sender, EventArgs e)
        {
            init_Music();
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            
            Settings_Window sw = new Settings_Window(mp);
            sw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            
            fl.Children.Add(sw);
        }

        private void Sw_BackBtn_Pressed()
        {
            fl.Children.Clear();
        }

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            // deck size, seat count and difficulty are chosen before anything is dealt
            Setup_Window sw = new Setup_Window();
            sw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            sw.Confirmed += Setup_Confirmed;
            fl.Children.Add(sw);
        }

        private void Setup_Confirmed(object setup)
        {
            mp.Stop();
            fl.Children.Clear();
            this.Content = new Game_Window((Game_Setup)setup);
        }

        private void Multiplayer_Click(object sender, RoutedEventArgs e)
        {
            Lobby_Window lw = new Lobby_Window();
            lw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            lw.Ready += Match_Ready;
            fl.Children.Add(lw);
        }

        private void Match_Ready(Game_Setup setup, Net.Game_Host host, Net.Game_Client client)
        {
            mp.Stop();
            fl.Children.Clear();
            this.Content = new Game_Window(setup, host, client);
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            Recors_Window rw = new Recors_Window();
            rw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            fl.Children.Add(rw);
        }
        private void Load_Click(object sender, RoutedEventArgs e)
        {
            load_Init();
        }
        private void load_Init()
        {
            Load_Window lw = new Load_Window(mp);
            lw.ReCreateBtn_Pressed += load_Init;
            lw.BackBtn_Pressed += Sw_BackBtn_Pressed;
            fl.Children.Add(lw);
        }
        private void Border_MouseEnter(object sender, MouseEventArgs e)
        {

        }
    }
}
