using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Fool_WPF
{
    class GameInfo
    {
        List<Card> deck;

        List<Card> hand;
        List<Card> Enem_hand;
        List<Card> hang;
        List<Card> temp_enemyHand;

        List<Card> table;
        List<Card> temp_table;

        Card Trump;
        int activeCards = 0;
        int score = 0;

        string str_event;
        int curturn;
        bool showDeck;
        bool showTrump;
        bool take;
        bool throwsUp = false;
        bool turn = true;

        public GameInfo(List<Card> d, List<Card> h, List<Card> eh, List<Card> teh, List<Card> ta, List<Card> tta, List<Card> hang, Card tr, ref int act, ref bool throws, ref bool turn, ref bool take, int curturn, string eventstr, int scorep, bool sdeck, bool sTrump)
        {
            this.curturn = curturn;
            str_event = eventstr;
            temp_table = tta;
            this.take = take;
            table = ta;
            deck = d;
            hand = h;
            this.hang = hang;
            showDeck = sdeck;
            showTrump = sTrump;
            Enem_hand = eh;
            temp_enemyHand = teh;
            Trump = tr;
            activeCards = act;
            throwsUp = throws;
            score = scorep;
            this.turn = turn;
        }

        public void SaveClass(List<Card> lst, BinaryWriter bw)
        {
            bw.Write(lst.Count);
            foreach (var item in lst)
            {
                SaveCard(item, bw);
            }
        }
        public void SaveCard(Card card, BinaryWriter bw)
        {
            bw.Write(card.Index);
            bw.Write(card.Suit);
        }
        public void SaveGame(string name)
        {
            if(!Directory.Exists(Environment.CurrentDirectory + "\\Saves"))
            {
                Directory.CreateDirectory(Environment.CurrentDirectory + "\\Saves");
            }
            BinaryWriter bw = new BinaryWriter(File.Open(Environment.CurrentDirectory + "\\Saves\\" +name + ".dat", FileMode.Create));
            bw.Write(name);
            bw.Write(curturn);
            bw.Write(table.Count);
            foreach (var item in table)
            {
                SaveCard(item, bw);
                bw.Write(Grid.GetColumn(item.Bord));
            }
            bw.Write(temp_table.Count);
            foreach (var item in temp_table)
            {
                SaveCard(item, bw);
                bw.Write(Grid.GetColumn(item.Bord));
                bw.Write(item.Bord.Margin.Left);
                bw.Write(item.Bord.Margin.Bottom);
            }
            SaveClass(deck, bw);
            SaveClass(hand, bw);
            SaveClass(Enem_hand, bw);
            SaveClass(temp_enemyHand, bw);
            SaveClass(hang, bw);
            SaveCard(Trump, bw);
            bw.Write(activeCards);
            bw.Write(throwsUp);
            bw.Write(turn);
            bw.Write(take);
            bw.Write(str_event);
            bw.Write(score);
            bw.Write(showDeck);
            bw.Write(showTrump);
            bw.Close();
        }

        public void loadClass(List<Card> lst, BinaryReader br)
        {
            lst.Clear();
            int cnt = br.ReadInt32();
            for (int i = 0; i < cnt; i++)
            {
                lst.Add(loadCard(br));
            }
        }
        public Card loadCard(BinaryReader br)
        {
            int ind = br.ReadInt32();
            int sui = br.ReadInt32();
            Image img = new Image();
            img.Source = new BitmapImage(new Uri(Environment.CurrentDirectory + "\\Resources\\Cards\\" + sui + "\\" + ind + ".png"));
            return new Card(ind,sui,img);
        }        
        public void LoadGame(string name, out int act, out bool throws, out bool turn, out bool take, out int cturn, out string str, out int scorep, out bool sdeck, out bool strump)
        {
            BinaryReader br = new BinaryReader(File.Open(Environment.CurrentDirectory + "\\Saves\\" + name + ".dat", FileMode.Open));
            br.ReadString();
            cturn = br.ReadInt32();
            int cnt = br.ReadInt32();
            for (int i = 0; i < cnt; i++)
            {
                table.Add(loadCard(br));
                int col = br.ReadInt32();
                Grid.SetColumn(table[i].Bord, col);
                Grid.SetRow(table[i].Bord, 1);
                table[i].Use = true;
                table[i].Add_Table_Animations();
            }
            cnt = br.ReadInt32();
            for (int i = 0; i < cnt; i++)
            {
                temp_table.Add(loadCard(br));
                int col = br.ReadInt32();
                Grid.SetColumn(temp_table[i].Bord, col);
                Grid.SetRow(temp_table[i].Bord, 1);
                double left = br.ReadDouble();
                double bot = br.ReadDouble();
                temp_table[i].Bord.Margin = new Thickness(left, 0, 0, bot);
                if (table.Contains(temp_table[i]))
                {
                    temp_table[i].Use = false;
                    temp_table[i].Remove_Table_Animations();
                }
            }
            loadClass(deck, br);
            loadClass(hand, br);
            loadClass(Enem_hand, br);
            loadClass(temp_enemyHand, br);
            loadClass(hang, br);
            int ind = br.ReadInt32();
            int sui = br.ReadInt32();
            Image img = new Image();
            img.Source = new BitmapImage(new Uri(Environment.CurrentDirectory + "\\Resources\\Cards\\" + sui + "\\" + ind + ".png"));
            Trump.Suit = sui;
            Trump.Index = ind;
            Trump.Img = img;
            act = br.ReadInt32();
            throws = br.ReadBoolean();
            turn = br.ReadBoolean();
            take = br.ReadBoolean();
            str = br.ReadString();
            scorep = br.ReadInt32();
            sdeck = br.ReadBoolean();
            strump = br.ReadBoolean();
            br.Close();
        }
    }
}
