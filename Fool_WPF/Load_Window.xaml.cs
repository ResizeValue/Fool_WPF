using System;
using System.Collections.Generic;
using System.IO;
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
    /// Логика взаимодействия для Load_Window.xaml
    /// </summary>
    public partial class Load_Window : UserControl
    {
        public event BackBtn_Pressed BackBtn_Pressed;
        public event ReCreateBtn_Pressed ReCreateBtn_Pressed;
        MediaPlayer music;
        public Load_Window(MediaPlayer mp)
        {
            InitializeComponent();
            music = mp;
            this.DataContext = new Saves();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            if (listBox1.SelectedIndex != -1)
            {
                music.Stop();
                string path = listBox1.SelectedValue.ToString();
                this.Content = null;
                Application.Current.MainWindow.Content = new Game_Window(path);
            }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (listBox1.SelectedIndex != -1)
            {
                Warning_Window ww = new Warning_Window("Confirm delete!");
                ww.BackBtn_Pressed += Ww_BackBtn_Pressed;
                ww.ContinueBtn_Pressed += Ww_ContinueBtn_Pressed;
                Window_Border.Child = ww;
            }
        }

        private void Ww_ContinueBtn_Pressed()
        {
            File.Delete("Saves\\" + listBox1.SelectedValue.ToString() + ".dat");
            ReCreateBtn_Pressed.Invoke();
        }

        private void Ww_BackBtn_Pressed()
        {
            Window_Border.Child = null;
        }

        private void close_Pressed(object sender, RoutedEventArgs e)
        {
            BackBtn_Pressed.Invoke();
        }
    }
}
