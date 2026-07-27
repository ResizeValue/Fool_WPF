using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Fool_WPF
{
    class Settings
    {
        bool fullscreen = true;
        string difficulty = "Easy";
        double sound = 50;
        double music = 50;
        
        

        public Settings()
        {
            if(File.Exists(Game_Paths.Settings))
            {
                string[] lst = File.ReadAllLines(Game_Paths.Settings);
                if (lst.Length >= 4)
                {
                    Boolean.TryParse(lst[0], out fullscreen);
                    difficulty = lst[1];
                    sound = ParseVolume(lst[2], sound);
                    music = ParseVolume(lst[3], music);
                }
            }
            else
            {
                SaveSettings();
            }
        }

        /// <summary>
        /// Volumes are written with the invariant culture, but a Settings.dat left over from an
        /// earlier build holds whatever the machine's locale produced ("32,93" on a comma-decimal
        /// system). Plain Double.Parse threw on the mismatch, so both forms are accepted and the
        /// stored default is kept if neither parses.
        /// </summary>
        private static double ParseVolume(string text, double fallback)
        {
            double value;
            if (Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return value;
            if (Double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
                return value;
            return fallback;
        }
        public bool Fullscreen
        {
            get => fullscreen;
            set
            {
                fullscreen = value;
            }
        }
        public string Difficulty
        {
            get => difficulty;
            set
            {
                difficulty = value;
            }
        }
        public double Music
        {
            get => music;
            set
            {
                music = value;
            }
        }
        public double Sound
        {
            get => sound;
            set
            {
                sound = value;
            }
        }

        public void SaveSettings()
        {
            List<string> lst = new List<string>();
            lst.Add(fullscreen.ToString());
            lst.Add(difficulty);
            lst.Add(sound.ToString(CultureInfo.InvariantCulture));
            lst.Add(music.ToString(CultureInfo.InvariantCulture));
            File.WriteAllLines(Game_Paths.Settings, lst);
        }
    }
}
