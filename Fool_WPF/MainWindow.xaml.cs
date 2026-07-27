using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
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
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;

        public MainWindow()
        {
            InitializeComponent();

            this.Content = new Main_Menu();
            this.SourceInitialized += MainWindow_SourceInitialized;
        }

        /// <summary>
        /// A white title bar sitting above a black interface looks broken, so ask DWM for the
        /// dark one. Only matters in windowed mode - fullscreen drops the chrome entirely.
        /// </summary>
        private void MainWindow_SourceInitialized(object sender, EventArgs e)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int on = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));

                // Dark mode alone still paints the caption with the user's accent colour, so
                // pin it explicitly. COLORREF is 0x00BBGGRR.
                int black = 0x00000000;
                int amber = 0x00008CFF;  // #FF8C00 with the bytes reversed
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref black, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref amber, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref amber, sizeof(int));
            }
            catch (DllNotFoundException) { } // pre-Windows 10 builds simply keep the light bar
        }
    }
}
