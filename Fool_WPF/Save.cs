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
            using BinaryReader br = new BinaryReader(File.Open(fileName, FileMode.Open));
            name = br.ReadString();
            turn = br.ReadInt32();
        }

        public override string ToString()
        {
            return name;
        }
    }
}
