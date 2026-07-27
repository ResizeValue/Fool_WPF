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
    /// Логика взаимодействия для Settings_Window.xaml
    /// </summary>
    public partial class Settings_Window : UserControl
    {
        public event BackBtn_Pressed BackBtn_Pressed;

        MediaPlayer mp1;
        Settings set = new Settings();
        public Settings_Window()
        {
            InitializeComponent();
            if (set.Fullscreen)
                FS_ChBox.IsChecked = true;
            Sound_Slider.Value = set.Sound;
            Music_Slider.Value = set.Music;
            if (set.Difficulty == "Easy")
            {
                easy_btn.IsChecked = true;
            }
            else if (set.Difficulty == "Medium")
            {
                medium_btn.IsChecked = true;
            }
            else
            {
                hard_btn.IsChecked = true;
            }
        }
        public Settings_Window(MediaPlayer mp) // read settings from file or set default
        {
            InitializeComponent();
            mp1 = mp;
            if (set.Fullscreen)
                FS_ChBox.IsChecked = true;
            Sound_Slider.Value = set.Sound;
            Music_Slider.Value = set.Music;
            if(set.Difficulty == "Easy")
            {
                easy_btn.IsChecked = true;
            }
            else if(set.Difficulty == "Medium")
            {
                medium_btn.IsChecked = true;
            }
            else
            {
                hard_btn.IsChecked = true;
            }
        }

        private void CheckBox_Checked(object sender, RoutedEventArgs e)
        {
            Application.Current.MainWindow.WindowStyle = WindowStyle.None;
            Application.Current.MainWindow.WindowState = WindowState.Maximized;
            Application.Current.MainWindow.ResizeMode = ResizeMode.NoResize;
        }

        private void FS_ChBox_Unchecked(object sender, RoutedEventArgs e)
        {
            Application.Current.MainWindow.WindowStyle = WindowStyle.SingleBorderWindow;
            Application.Current.MainWindow.WindowState = WindowState.Normal;
            Application.Current.MainWindow.ResizeMode = ResizeMode.CanResize;
        }
        private void close_Pressed(object sender, RoutedEventArgs e)
        {
            set.Sound = Sound_Slider.Value;
            set.Music = Music_Slider.Value;
            set.Fullscreen = FS_ChBox.IsChecked.Value;
            if (easy_btn.IsChecked.Value)
            {
                set.Difficulty = "Easy";
            }
            else if (medium_btn.IsChecked.Value)
            {
                set.Difficulty = "Medium";
            }
            else
            {
                set.Difficulty = "Hard";
            }
            set.SaveSettings();
            BackBtn_Pressed.Invoke();
        }

        private void Music_Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (mp1 != null) // the parameterless constructor leaves it unset
                mp1.Volume = Music_Slider.Value/100;
        }

    }
}
