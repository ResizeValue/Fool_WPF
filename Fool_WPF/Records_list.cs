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
            if (File.Exists("Records.dat"))
            {
                string[] str = File.ReadAllLines("Records.dat");
                foreach (var item in str)
                {
                    lst.Add(Int32.Parse(item));
                }
            }
            else
            {
                File.Create("Records.dat");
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
            File.WriteAllLines("Records.dat", save_lst);
        }
        public List<int> Records()
        {
            return lst;
        }
    }
}
