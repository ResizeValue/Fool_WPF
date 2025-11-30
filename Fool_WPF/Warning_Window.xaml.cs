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
    /// Логика взаимодействия для Warning_Window.xaml
    /// </summary>
    public partial class Warning_Window : UserControl
    {
        public event ContinueBtn_Pressed ContinueBtn_Pressed;
        public event BackBtn_Pressed BackBtn_Pressed;
        public Warning_Window(string str)
        {
            InitializeComponent();
            war_label.Content = str;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            ContinueBtn_Pressed.Invoke();
        }

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {
            BackBtn_Pressed.Invoke();
        }
    }
}
