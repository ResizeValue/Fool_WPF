using System;
using System.Collections.Generic;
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
            if(File.Exists("Settings.dat"))
            {
                string[] lst = File.ReadAllLines("Settings.dat");
                fullscreen = Boolean.Parse(lst[0]);
                difficulty = lst[1];
                sound = Double.Parse(lst[2]);
                music = Double.Parse(lst[3]);
            }
            else
            {
                List<string> lst = new List<string>();
                lst.Add(fullscreen.ToString());
                lst.Add(difficulty);
                lst.Add(sound.ToString());
                lst.Add(music.ToString());
                File.WriteAllLines("Settings.dat", lst);
            }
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
            lst.Add(sound.ToString());
            lst.Add(music.ToString());
            File.WriteAllLines("Settings.dat", lst);
        }
    }
}
