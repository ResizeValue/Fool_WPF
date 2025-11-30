using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Fool_WPF
{
    public class SaveInfo
    {
        string name;
        int turn;

        public SaveInfo(string fileName)
        {
            BinaryReader br = new BinaryReader(File.Open(fileName, FileMode.Open));
            name = br.ReadString();
            turn = br.ReadInt32();
            br.Close();
        }

        public override string ToString()
        {
            return name;
        }
    }
}
