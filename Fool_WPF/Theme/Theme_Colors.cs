using System.Windows.Media;

namespace Fool_WPF
{
    /// <summary>
    /// Card state is shown as a coloured glow rather than a border. The card art already draws
    /// its own chamfered frame, so an extra rectangular Border outline sat outside it and read
    /// as a second, wrong-shaped edge.
    ///
    /// Suit hues match the generated art (see tools/CardGen). Keep the two in step.
    /// </summary>
    static class Theme_Colors
    {
        /// <summary>In hand and legal to play.</summary>
        public static readonly Color Playable = Color.FromRgb(0xFF, 0x8C, 0x00);

        /// <summary>Attack card the selected card can beat.</summary>
        public static readonly Color CanBeat = Color.FromRgb(0x35, 0xE0, 0x8F);

        /// <summary>Attack card the selected card cannot beat.</summary>
        public static readonly Color CannotBeat = Color.FromRgb(0xFF, 0x3B, 0x30);

        public static readonly Color Diamonds = Color.FromRgb(0xFF, 0x9E, 0x1F);
        public static readonly Color Clubs = Color.FromRgb(0x35, 0xE0, 0x8F);
        public static readonly Color Hearts = Color.FromRgb(0xFF, 0x45, 0x60);
        public static readonly Color Spades = Color.FromRgb(0x4F, 0xC3, 0xFF);
        public static readonly Color Joker = Color.FromRgb(0xC7, 0x7D, 0xFF);

        public static Color Suit(int suit)
        {
            switch (suit)
            {
                case Card_Suit.Diamonds: return Diamonds;
                case Card_Suit.Clubs: return Clubs;
                case Card_Suit.Hearts: return Hearts;
                case Card_Suit.Spades: return Spades;
                default: return Joker;
            }
        }
    }
}
