using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Fool_WPF
{
    public class Saves : List<SaveInfo>
    {
        public Saves()
        {
            // Only SaveGame used to create this directory, so opening Load before ever
            // saving threw DirectoryNotFoundException.
            Game_Paths.EnsureSavesDir();
            DirectoryInfo dinfo = new DirectoryInfo(Game_Paths.SavesDir);

            foreach (var item in dinfo.GetFiles())
            {
                if(item.Extension == ".dat")
                {
                    Add(new SaveInfo(item.FullName));
                }
            }
        }

        public bool isContains(string str)
        {
            SaveInfo si = new SaveInfo(str);
            if(Contains(si))
            {
                return true;
            }
            return false;
        }
    }
}
