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
    /// Логика взаимодействия для Recors_Window.xaml
    /// </summary>
    public partial class Recors_Window : UserControl
    {
        public event BackBtn_Pressed BackBtn_Pressed;
        public Recors_Window()
        {
            InitializeComponent();
            Records_list lst = new Records_list();
            this.DataContext = lst.Records();
        }

        private void Close_Btn_Click(object sender, RoutedEventArgs e)
        {
            this.Content = new Main_Menu();
        }

        private void close_Pressed(object sender, RoutedEventArgs e)
        {
            BackBtn_Pressed.Invoke();
        }
    }
}
