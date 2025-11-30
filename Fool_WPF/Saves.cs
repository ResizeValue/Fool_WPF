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
            DirectoryInfo dinfo = new DirectoryInfo(Environment.CurrentDirectory + "\\Saves");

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
