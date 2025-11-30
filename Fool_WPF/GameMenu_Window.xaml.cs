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
    /// Логика взаимодействия для GameMenu_Window.xaml
    /// </summary>
    public partial class GameMenu_Window : UserControl
    {
        public event SaveBtn_Pressed Savebtn_Pressed;
        public event LoadBtn_Pressed LoadBtn_Pressed;
        public event SaveBtn_Pressed Settingbtn_Pressed;
        public event RetryBtn_Pressed RetryBtn_Pressed;
        public event BackBtn_Pressed BackBtn_Pressed;
        public GameMenu_Window()
        {
            InitializeComponent();
        }

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            RetryBtn_Pressed.Invoke();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            Savebtn_Pressed.Invoke();
        }

        private void Load_Click(object sender, RoutedEventArgs e)
        {
            LoadBtn_Pressed.Invoke();
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            Settingbtn_Pressed.Invoke();
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            BackBtn_Pressed.Invoke();
        }
    }
}
