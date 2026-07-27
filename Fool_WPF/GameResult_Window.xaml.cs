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
    /// Логика взаимодействия для GameResult_Window.xaml
    /// </summary>
    public partial class GameResult_Window : UserControl
    {
        public event BackBtn_Pressed BackBtn_Pressed;
        public event RetryBtn_Pressed RetryBtn_Pressed;
        public GameResult_Window(int index, int score)
        {
            InitializeComponent();
            score_tb.Text = score.ToString();
            if(index == 1)
            {
                result_tb.Foreground = (Brush)FindResource("Br.Ok");
                result_tb.Text = "VICTORY";
            }
            else if(index == 2)
            {
                result_tb.Foreground = (Brush)FindResource("Br.Bad");
                result_tb.Text = "DEFEAT";
            }
            else
            {
                result_tb.Foreground = (Brush)FindResource("Br.Accent");
                result_tb.Text = "DRAW";
            }
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            BackBtn_Pressed.Invoke();
        }

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            RetryBtn_Pressed.Invoke();
        }
    }
}
