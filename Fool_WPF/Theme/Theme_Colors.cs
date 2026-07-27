using System.Windows.Media;

namespace Fool_WPF
{
    /// <summary>
    /// Card borders are built in code rather than XAML, so the theme's accent colours are
    /// mirrored here. Frozen brushes - they are handed to dozens of cards and never change.
    /// Keep in step with Theme/Endfield.xaml.
    /// </summary>
    static class Theme_Colors
    {
        /// <summary>In hand and legal to play.</summary>
        public static readonly Brush Playable = Freeze(Color.FromRgb(0xFF, 0x8C, 0x00));

        /// <summary>Lying on the table, not currently actionable.</summary>
        public static readonly Brush OnTable = Freeze(Color.FromArgb(0x59, 0xFF, 0x8C, 0x00));

        /// <summary>Attack card the selected card can beat.</summary>
        public static readonly Brush CanBeat = Freeze(Color.FromRgb(0x00, 0xFF, 0x66));

        /// <summary>Attack card the selected card cannot beat.</summary>
        public static readonly Brush CannotBeat = Freeze(Color.FromRgb(0xFF, 0x3B, 0x30));

        static Brush Freeze(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
