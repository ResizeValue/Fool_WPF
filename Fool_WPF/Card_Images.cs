using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media.Imaging;

namespace Fool_WPF
{
    /// <summary>
    /// Card faces and the card back are deployed next to the executable rather than embedded,
    /// so they are read from disk. They used to be re-decoded on every deal - and set_BackImage
    /// runs for every card that leaves the deck - so they are decoded once and cached here.
    /// A missing file reports what is actually wrong instead of surfacing as a bare
    /// DirectoryNotFoundException from deep inside the deal animation.
    /// </summary>
    static class Card_Images
    {
        static readonly Dictionary<string, BitmapImage> cache = new Dictionary<string, BitmapImage>();

        public static BitmapImage Face(int index, int suit)
        {
            return Load(Path.Combine(Game_Paths.Cards, suit.ToString(), index + ".png"));
        }

        public static BitmapImage Back()
        {
            return Load(Path.Combine(Game_Paths.Cards, "Back.png"));
        }

        static BitmapImage Load(string path)
        {
            BitmapImage cached;
            if (cache.TryGetValue(path, out cached))
                return cached;

            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    "Card image not found: " + path +
                    Environment.NewLine +
                    "Resources\\Cards\\{suit 0-3}\\{index 0-8}.png and Back.png must be deployed next to the executable.",
                    path);
            }

            BitmapImage img = new BitmapImage();
            img.BeginInit();
            img.UriSource = new Uri(path);
            img.CacheOption = BitmapCacheOption.OnLoad; // read now so the file is not left locked
            img.EndInit();
            img.Freeze();                               // shared across the UI without re-decoding

            cache[path] = img;
            return img;
        }
    }
}
