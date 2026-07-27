using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Controls;

namespace Fool_WPF
{
    /// <summary>
    /// Save and restore a match. Replaces GameInfo, which could only describe a two-hand game.
    ///
    /// Layout, after the name and turn header that SaveInfo reads for the load list:
    ///   "FOOL2", deckSize, playerCount, difficulty, attacker, defender, score, turn, trumpTaken,
    ///   trump card, deck, discard, table (attack + optional answer), then each player's hand.
    ///
    /// Saves written by the original build have no magic string. They are still readable: their
    /// rank indices ran 0..8 for 6..A, so they are shifted up by Card_Rank.Six to match the
    /// 0..12 = 2..A scheme used now.
    /// </summary>
    class Game_State
    {
        const string Magic = "FOOL2";
        const int LegacyRankShift = Card_Rank.Six;

        public Game_Setup Setup = new Game_Setup();
        public List<List<Card>> Hands = new List<List<Card>>();
        public List<bool> Finished = new List<bool>();
        public List<Card> Deck = new List<Card>();
        public List<Card> Discard = new List<Card>();
        public List<Attack> Table = new List<Attack>();
        public Card Trump;
        public int Attacker, Defender, Score, Turn = 1;
        public bool TrumpTaken;

        public Game_State() { }

        internal Game_State(Game_Window g)
        {
            Setup = g.Setup;
            Attacker = g.AttackerSeat;
            Defender = g.DefenderSeat;
            Score = g.Score;
            Turn = g.TurnNo;
            Trump = g.TrumpCard;
            TrumpTaken = g.TrumpTaken;
            Deck = new List<Card>(g.Deck);
            Discard = new List<Card>(g.Discard);
            Table = new List<Attack>(g.Table);
            foreach (Player p in g.Players)
            {
                Hands.Add(new List<Card>(p.Hand));
                Finished.Add(p.Finished);
            }
        }

        internal void ApplyTo(Game_Window g)
        {
            g.AttackerSeat = Attacker;
            g.DefenderSeat = Defender;
            g.Score = Score;
            g.TurnNo = Turn;
            g.TrumpTaken = TrumpTaken;

            g.Deck.Clear(); g.Deck.AddRange(Deck);
            g.Discard.Clear(); g.Discard.AddRange(Discard);
            g.Table.Clear(); g.Table.AddRange(Table);

            g.Players.Clear();
            string[] names = { "YOU", "BOT-A", "BOT-B", "BOT-C" };
            for (int i = 0; i < Hands.Count; i++)
            {
                Player p = new Player(i, i == 0, names[Math.Min(i, names.Length - 1)]);
                p.Hand.AddRange(Hands[i]);
                p.Finished = i < Finished.Count && Finished[i];
                g.Players.Add(p);
            }

            typeof(Game_Window).GetField("trumpCard",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.SetValue(g, Trump);
        }

        // ---------- write ----------

        public void Save(string name)
        {
            Game_Paths.EnsureSavesDir();
            using BinaryWriter w = new BinaryWriter(File.Open(Game_Paths.Save(name), FileMode.Create));

            w.Write(name);
            w.Write(Turn);
            w.Write(Magic);

            w.Write(Setup.DeckSize);
            w.Write(Setup.PlayerCount);
            w.Write((int)Setup.Level);
            w.Write(Attacker);
            w.Write(Defender);
            w.Write(Score);
            w.Write(TrumpTaken);

            WriteCard(w, Trump);
            WriteList(w, Deck);
            WriteList(w, Discard);

            w.Write(Table.Count);
            foreach (Attack a in Table)
            {
                WriteCard(w, a.Card);
                w.Write(a.Column);
                w.Write(a.Answer != null);
                if (a.Answer != null) WriteCard(w, a.Answer);
            }

            w.Write(Hands.Count);
            for (int i = 0; i < Hands.Count; i++)
            {
                WriteList(w, Hands[i]);
                w.Write(i < Finished.Count && Finished[i]);
            }
        }

        static void WriteCard(BinaryWriter w, Card c)
        {
            w.Write(c == null ? -1 : c.Index);
            w.Write(c == null ? -1 : c.Suit);
        }

        static void WriteList(BinaryWriter w, List<Card> list)
        {
            w.Write(list.Count);
            foreach (Card c in list) WriteCard(w, c);
        }

        // ---------- read ----------

        public static Game_State Load(string name)
        {
            try
            {
                using BinaryReader r = new BinaryReader(File.Open(Game_Paths.Save(name), FileMode.Open));

                r.ReadString();                 // save name
                int turn = r.ReadInt32();

                string magic = TryReadString(r);
                return magic == Magic ? ReadV2(r, turn) : ReadLegacy(name);
            }
            catch (EndOfStreamException) { return null; }   // truncated file
            catch (IOException) { return null; }            // missing or locked
        }

        static string TryReadString(BinaryReader r)
        {
            long pos = r.BaseStream.Position;
            try
            {
                string s = r.ReadString();
                if (s == Magic) return s;
            }
            catch (Exception) { /* not a string here - it is an old save */ }
            r.BaseStream.Position = pos;
            return null;
        }

        static Game_State ReadV2(BinaryReader r, int turn)
        {
            Game_State st = new Game_State { Turn = turn };

            st.Setup = new Game_Setup
            {
                DeckSize = r.ReadInt32(),
                PlayerCount = r.ReadInt32(),
                Level = (Difficulty)r.ReadInt32()
            };
            st.Attacker = r.ReadInt32();
            st.Defender = r.ReadInt32();
            st.Score = r.ReadInt32();
            st.TrumpTaken = r.ReadBoolean();

            st.Trump = ReadCard(r);
            st.Deck = ReadList(r);
            st.Discard = ReadList(r);

            int tableCount = r.ReadInt32();
            for (int i = 0; i < tableCount; i++)
            {
                Card c = ReadCard(r);
                int col = r.ReadInt32();
                Attack a = new Attack(c, col);
                if (r.ReadBoolean()) a.Answer = ReadCard(r);
                st.Table.Add(a);
            }

            int hands = r.ReadInt32();
            for (int i = 0; i < hands; i++)
            {
                st.Hands.Add(ReadList(r));
                st.Finished.Add(r.ReadBoolean());
            }
            return st;
        }

        /// <summary>
        /// Original two-player format. Rank indices ran 0..8 for 6..A, so everything shifts up
        /// by four. The old file also split the table across two loosely-related lists; only the
        /// attack cards and their answers can be recovered, which is enough to resume.
        /// </summary>
        static Game_State ReadLegacy(string name)
        {
            using BinaryReader r = new BinaryReader(File.Open(Game_Paths.Save(name), FileMode.Open));

            Game_State st = new Game_State();
            st.Setup = new Game_Setup { DeckSize = 36, PlayerCount = 2, Level = Difficulty.Medium };

            r.ReadString();
            st.Turn = r.ReadInt32();

            List<Card> attacks = new List<Card>();
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) { attacks.Add(ReadCard(r, LegacyRankShift)); r.ReadInt32(); }

            List<Card> involved = new List<Card>();
            n = r.ReadInt32();
            for (int i = 0; i < n; i++)
            {
                involved.Add(ReadCard(r, LegacyRankShift));
                r.ReadInt32(); r.ReadDouble(); r.ReadDouble();
            }

            st.Deck = ReadList(r, LegacyRankShift);
            List<Card> human = ReadList(r, LegacyRankShift);
            List<Card> bot = ReadList(r, LegacyRankShift);
            ReadList(r, LegacyRankShift);                 // temp enemy hand, transient
            st.Discard = ReadList(r, LegacyRankShift);
            st.Trump = ReadCard(r, LegacyRankShift);

            r.ReadInt32();                                 // activeCards
            r.ReadBoolean();                               // throwsUp
            bool humanAttacks = r.ReadBoolean();
            r.ReadBoolean();                               // take
            r.ReadString();                                // status text
            st.Score = r.ReadInt32();
            r.ReadBoolean();                               // showDeck
            st.TrumpTaken = !r.ReadBoolean();

            // pair each attack with an answer where the old file recorded one
            foreach (Card a in attacks)
            {
                Attack at = new Attack(a, st.Table.Count);
                Card answer = involved.Find(c => c != a && !attacks.Contains(c));
                if (answer != null) { at.Answer = answer; involved.Remove(answer); }
                st.Table.Add(at);
            }

            st.Hands.Add(human); st.Finished.Add(false);
            st.Hands.Add(bot); st.Finished.Add(false);
            st.Attacker = humanAttacks ? 0 : 1;
            st.Defender = humanAttacks ? 1 : 0;
            return st;
        }

        static Card ReadCard(BinaryReader r, int shift = 0)
        {
            int index = r.ReadInt32();
            int suit = r.ReadInt32();
            if (index < 0) return null;
            if (suit != Card_Suit.Joker) index += shift;

            Image img = new Image { Source = Card_Images.Face(index, suit) };
            return new Card(index, suit, img);
        }

        static List<Card> ReadList(BinaryReader r, int shift = 0)
        {
            List<Card> list = new List<Card>();
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++)
            {
                Card c = ReadCard(r, shift);
                if (c != null) list.Add(c);
            }
            return list;
        }
    }
}
