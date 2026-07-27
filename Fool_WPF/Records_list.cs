using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Fool_WPF
{
    class Records_list
    {
        List<int> lst = new List<int>();
        public Records_list()
        {
            if (File.Exists(Game_Paths.Records))
            {
                string[] str = File.ReadAllLines(Game_Paths.Records);
                foreach (var item in str)
                {
                    // A blank or corrupted line used to take down the whole records screen.
                    int record;
                    if (Int32.TryParse(item, out record))
                        lst.Add(record);
                }
            }
            else
            {
                // File.Create left the handle open, so the Save() later in the same session
                // could fail with "the process cannot access the file".
                File.WriteAllText(Game_Paths.Records, String.Empty);
            }
            lst.Sort();
            lst.Reverse();
        }

        public void AddRecord(int record)
        {
            lst.Add(record);
        }
        public void Save()
        {
            List<string> save_lst = new List<string>();
            foreach (var item in lst)
            {
                save_lst.Add(item.ToString());
            }
            File.WriteAllLines(Game_Paths.Records, save_lst);
        }
        public List<int> Records()
        {
            return lst;
        }
    }
}
