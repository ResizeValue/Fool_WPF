using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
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

namespace Fool_WPF
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public delegate void Card_Select(object card);
    public delegate void SaveBtn_Pressed();
    public delegate void MusicVol_Changed(double vol);
    public delegate void LoadBtn_Pressed();
    public delegate void CloseBtn_Pressed();
    public delegate void ContinueBtn_Pressed();
    public delegate void RetryBtn_Pressed();
    public delegate void SettingBtn_Pressed();
    public delegate void BackBtn_Pressed();
    public delegate void ReCreateBtn_Pressed();
    public delegate void Save_FileName(string filename);
    public partial class MainWindow : Window
    {

        public MainWindow()
        {
            InitializeComponent();

            this.Content = new Main_Menu();
        }

    }
}
