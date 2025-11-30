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
    /// Логика взаимодействия для Savegame_Window.xaml
    /// </summary>
    public partial class Savegame_Window : UserControl
    {
        public event Save_FileName Save_FileName;
        public event BackBtn_Pressed BackBtn_Pressed;
        public event ReCreateBtn_Pressed ReCreateBtn_Pressed;
        Saves sav;
        bool flag;
        public Savegame_Window()
        {
            InitializeComponent();
            sav = new Saves();
            this.DataContext = sav;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            flag = true;
            if(fileName_tb.Text.Length > 0)
            {
                if(File.Exists(Environment.CurrentDirectory + "\\Saves\\" + fileName_tb.Text + ".dat"))
                {
                    Warning_Window ww = new Warning_Window("Name is already used!");
                    ww.BackBtn_Pressed += Ww_BackBtn_Pressed;
                    ww.ContinueBtn_Pressed += Ww_ContinueBtn_Pressed;
                    Window_Border.Child = ww;
                }
                else
                {
                    Save_FileName.Invoke(fileName_tb.Text);
                }
            }
        }

        private void Ww_ContinueBtn_Pressed()
        {
            if (flag)
                Save_FileName.Invoke(fileName_tb.Text);
            else
            {
                File.Delete("Saves\\" + listBox1.SelectedValue.ToString() + ".dat");
                ReCreateBtn_Pressed.Invoke();
            }
        }

        private void Ww_BackBtn_Pressed()
        {
            Window_Border.Child = null;
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            flag = false;
            if(listBox1.SelectedIndex != -1)
            {
                Warning_Window ww = new Warning_Window("Confirm delete!");
                ww.BackBtn_Pressed += Ww_BackBtn_Pressed;
                ww.ContinueBtn_Pressed += Ww_ContinueBtn_Pressed;
                Window_Border.Child = ww;
            }
        }

        private void close_Pressed(object sender, RoutedEventArgs e)
        {
            BackBtn_Pressed.Invoke();
        }
    }
}
