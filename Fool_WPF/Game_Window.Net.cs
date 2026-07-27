using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Fool_WPF.Net;

namespace Fool_WPF
{
    /// <summary>
    /// Networking half of Game_Window.
    ///
    /// The host runs the only real simulation and pushes a snapshot to each peer after anything
    /// changes. Snapshots are built per recipient so a client is never sent another player's
    /// hand - there is nothing to cheat with on the wire. Clients hold no rules at all: they
    /// render what arrives and send intents back.
    /// </summary>
    public partial class Game_Window
    {
        // ---------------- host side ----------------

        /// <summary>Send every connected peer its own view of the table.</summary>
        void Push()
        {
            if (!Hosting) return;
            foreach (int seat in netHost.Remote_Seats())
                netHost.Send_State(seat, Snapshot_For(seat));
        }

        Snapshot_Dto Snapshot_For(int seat)
        {
            Snapshot_Dto s = new Snapshot_Dto
            {
                Seats = players.Select(p => new Seat_Dto
                {
                    Name = p.Seat == seat ? "YOU" : p.Name,
                    Count = p.Hand.Count,
                    Finished = p.Finished,
                    IsBot = p.IsBot,
                    // only the recipient's own cards travel
                    Hand = p.Seat == seat ? p.Hand.Select(Dto).ToArray() : null
                }).ToArray(),

                Table = table.Select(a => new Attack_Dto
                {
                    Card = Dto(a.Card),
                    Answer = a.Answer == null ? null : Dto(a.Answer)
                }).ToArray(),

                Trump = trumpCard == null ? null : Dto(trumpCard),
                TrumpSuit = trump,
                DeckLeft = deck.Count,
                DiscardCount = discard.Count,
                TrumpVisible = !trumpTaken,
                Attacker = attackerSeat,
                Defender = defenderSeat,
                YourSeat = seat,
                DeckSize = setup.DeckSize,
                Over = phase == Phase.Over,
                Score = 0
            };

            bool mine = (phase == Phase.Attack && attackerSeat == seat)
                     || (phase == Phase.Defend && defenderSeat == seat);
            s.YourMove = mine;
            s.Prompt = phase == Phase.Over ? "MATCH OVER"
                     : mine ? (phase == Phase.Defend ? "BEAT IT  ·  OR TAKE"
                                                     : table.Count == 0 ? "PLAY A CARD" : "THROW IN  ·  OR DONE")
                     : "WAITING FOR " + players[phase == Phase.Defend ? defenderSeat : attackerSeat].Name;
            return s;
        }

        static Card_Dto Dto(Card c) => new Card_Dto(c.Index, c.Suit);

        /// <summary>An intent arrived from a peer. Validate it against the real state, then run it.</summary>
        void Net_Input(int seat, Net_Message m)
        {
            Dispatcher.Invoke(() =>
            {
                if (!Hosting || phase == Phase.Over || phase == Phase.Resolving) return;
                if (seat < 0 || seat >= players.Count) return;
                Player p = players[seat];

                switch (m.Act)
                {
                    case Net_Act.Attack:
                        if (phase != Phase.Attack || attackerSeat != seat) return;
                        List<Card> cards = Cards_From(p, m.Cards);
                        if (cards.Count == 0 || cards.Count > Attack_Room()) return;
                        if (cards.Any(c => c.Index != cards[0].Index)) return;      // one rank only
                        if (table.Count > 0 && !Rank_On_Table(cards[0].Index)) return;
                        Remote_Attack(p, cards, 0);
                        break;

                    case Net_Act.Beat:
                        if (phase != Phase.Defend || defenderSeat != seat) return;
                        if (m.AttackIndex < 0 || m.AttackIndex >= table.Count) return;
                        Attack target = table[m.AttackIndex];
                        if (target.Beaten) return;
                        List<Card> answer = Cards_From(p, m.Cards);
                        if (answer.Count != 1) return;
                        if (!Fool_Ai.Beats(answer[0], target.Card, trump)) return;
                        Beat(p, target, answer[0], Begin_Defend);
                        break;

                    case Net_Act.Take:
                        if (phase == Phase.Defend && defenderSeat == seat) Take_Table();
                        break;

                    case Net_Act.Done:
                        if (phase == Phase.Attack && attackerSeat == seat) Attack_Over();
                        break;
                }
            });
        }

        static List<Card> Cards_From(Player p, int[] indices)
        {
            List<Card> picked = new List<Card>();
            if (indices == null) return picked;
            foreach (int i in indices.Distinct())
                if (i >= 0 && i < p.Hand.Count) picked.Add(p.Hand[i]);
            return picked;
        }

        void Remote_Attack(Player p, List<Card> cards, int i)
        {
            if (i >= cards.Count) { Begin_Defend(); return; }
            Play_Attack(p, cards[i], () => Remote_Attack(p, cards, i + 1));
        }

        // ---------------- client side ----------------

        /// <summary>Rebuild the whole board from a snapshot. Clients hold no rules of their own.</summary>
        void Net_State(Snapshot_Dto s)
        {
            if (s == null) return;

            localSeat = s.YourSeat;
            attackerSeat = s.Attacker;
            defenderSeat = s.Defender;
            trump = s.TrumpSuit;
            netDeckLeft = s.DeckLeft;
            netDiscard = s.DiscardCount;
            trumpTaken = !s.TrumpVisible;
            setup.DeckSize = s.DeckSize;

            bool rebuildSeats = players.Count != s.Seats.Length;
            if (rebuildSeats)
            {
                players.Clear();
                for (int i = 0; i < s.Seats.Length; i++)
                    players.Add(new Player(i, i == s.YourSeat, s.Seats[i].Name));
                setup.PlayerCount = players.Count;
            }

            for (int i = 0; i < s.Seats.Length; i++)
            {
                Player p = players[i];
                p.Name = s.Seats[i].Name;
                p.IsHuman = i == s.YourSeat;
                p.IsBot = s.Seats[i].IsBot;
                p.Finished = s.Seats[i].Finished;
                p.Hand.Clear();

                if (s.Seats[i].Hand != null)
                {
                    foreach (Card_Dto d in s.Seats[i].Hand) p.Hand.Add(Live(d));
                }
                else
                {
                    // face-down filler so counts and layout still work
                    for (int n = 0; n < s.Seats[i].Count; n++)
                        p.Hand.Add(Live(new Card_Dto(Card_Rank.Ace, Card_Suit.Spades)));
                }
            }

            if (rebuildSeats) Seat_Layout();

            table.Clear();
            TableField.Children.Clear();
            foreach (Attack_Dto a in s.Table)
            {
                Attack at = new Attack(Live(a.Card), table.Count);
                if (a.Answer != null) at.Answer = Live(a.Answer);
                table.Add(at);
            }

            if (s.Trump != null)
            {
                trumpCard = Live(s.Trump);
                TrumpImg.Source = trumpCard.Img.Source;
            }

            phase = s.Over ? Phase.Over : (s.Defender >= 0 && table.Any(a => !a.Beaten) ? Phase.Defend : Phase.Attack);
            selected.Clear();

            Render_All_Hands();
            Render_Table();
            Update_Counts();
            Prompt(s.Prompt ?? "");
            modeTag.Text = "MULTIPLAYER  ·  SEAT " + (localSeat + 1);
        }

        Card Live(Card_Dto d)
        {
            Image img = new Image { Source = Card_Images.Face(d.R, d.S) };
            Card c = new Card(d.R, d.S, img);
            c.Card_Select += Card_Clicked;
            return c;
        }

        void Net_Dropped(string why)
        {
            Prompt("DISCONNECTED");
            Warning_Window w = new Warning_Window(why ?? "Connection lost");
            w.ContinueBtn_Pressed += () => { music.Stop(); Content = new Main_Menu(); };
            w.BackBtn_Pressed += () => { music.Stop(); Content = new Main_Menu(); };
            Window_Border.Child = w;
        }

        /// <summary>Client-side input: never mutate, just tell the host what was wanted.</summary>
        bool Send_Intent_Attack(List<Card> cards)
        {
            if (!Joining) return false;
            int[] idx = cards.Select(c => players[localSeat].Hand.IndexOf(c)).Where(i => i >= 0).ToArray();
            if (idx.Length == 0) return true;
            netClient.Send_Attack(idx);
            selected.Clear();
            Render_Hand(players[localSeat]);
            Prompt("SENT…");
            return true;
        }

        bool Send_Intent_Beat(int attackIndex, Card answer)
        {
            if (!Joining) return false;
            int idx = players[localSeat].Hand.IndexOf(answer);
            if (idx < 0) return true;
            netClient.Send_Beat(attackIndex, idx);
            selected.Clear();
            Render_Hand(players[localSeat]);
            Prompt("SENT…");
            return true;
        }

        void Net_Leave()
        {
            netHost?.Dispose();
            netClient?.Dispose();
            netHost = null;
            netClient = null;
        }
    }
}
