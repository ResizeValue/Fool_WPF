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
                Phase = (int)phase,
                Score = players[seat].Score,
                Result = Match_Result(seat)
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

        /// <summary>1 win, 2 loss, 3 draw - from that seat's point of view, not the host's.</summary>
        int Match_Result(int seat)
        {
            if (phase != Phase.Over) return 0;
            Player loser = players.FirstOrDefault(p => p.StillIn);
            if (loser == null) return 3;
            return loser.Seat == seat ? 2 : 1;
        }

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

        /// <summary>
        /// Resolve the cards a peer named. They travel as rank+suit, never as hand positions:
        /// the client sorts its hand to display it, so an index means something different at
        /// each end and the host would play a card the guest never chose.
        /// </summary>
        static List<Card> Cards_From(Player p, int[] keys)
        {
            List<Card> picked = new List<Card>();
            if (keys == null) return picked;

            foreach (int k in keys)
            {
                Card match = p.Hand.FirstOrDefault(c => Key(c) == k && !picked.Contains(c));
                if (match != null) picked.Add(match);
            }
            return picked;
        }

        void Remote_Attack(Player p, List<Card> cards, int i)
        {
            if (i >= cards.Count) { Begin_Defend(); return; }
            Play_Attack(p, cards[i], () => Remote_Attack(p, cards, i + 1));
        }

        // ---------------- client side ----------------

        /// <summary>
        /// Rebuild the whole board from a snapshot. Clients hold no rules of their own.
        ///
        /// Every snapshot replaces every Card object, so nothing can be animated by identity.
        /// What changed is worked out by comparing rank+suit against the board we were already
        /// showing, and only the difference is flown in - otherwise a guest sees cards teleport.
        /// </summary>
        void Net_State(Snapshot_Dto s)
        {
            if (s == null) return;

            // ---- capture what is leaving, while it still has somewhere to fly from ----
            bool roundEnded = table.Count > 0 && s.Table.Length == 0;
            bool wasTaken = roundEnded && s.DiscardCount <= netDiscard;
            int oldDefender = defenderSeat;

            List<Card> leaving = new List<Card>();
            if (roundEnded)
                foreach (Attack a in table)
                {
                    leaving.Add(a.Card);
                    if (a.Answer != null) leaving.Add(a.Answer);
                }

            Dictionary<int, int> tableBefore = Multiset(table.SelectMany(
                a => a.Answer == null ? new[] { Key(a.Card) } : new[] { Key(a.Card), Key(a.Answer) }));

            Dictionary<int, int> handBefore = Multiset(players.Count > localSeat
                ? players[localSeat].Hand.Select(Key) : Enumerable.Empty<int>());

            List<int> wasSelected = selected.Select(Key).ToList();

            if (roundEnded) Sweep_Round(leaving, oldDefender, wasTaken);

            localSeat = s.YourSeat;
            attackerSeat = s.Attacker;
            defenderSeat = s.Defender;
            trump = s.TrumpSuit;
            netDeckLeft = s.DeckLeft;
            netDiscard = s.DiscardCount;
            trumpTaken = !s.TrumpVisible;
            setup.DeckSize = s.DeckSize;
            score = s.Score;              // the host scores each seat; show the guest its own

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

                // Cards start unclickable. The host turns an attack on as it plays it; here the
                // table is rebuilt from scratch, so without this the defender clicks an attack
                // to beat it and nothing whatsoever happens.
                at.Card.Use = true;

                if (a.Answer != null) at.Answer = Live(a.Answer);
                table.Add(at);
            }

            if (s.Trump != null)
            {
                bool firstTrump = trumpCard == null;
                trumpCard = Live(s.Trump);
                TrumpImg.Source = trumpCard.Img.Source;

                // The host lights the trump in Build_Deck. A client has no deck-building step,
                // so its trump card just sat there unlit next to the deck.
                if (firstTrump) Card_Fx.Breathe(TrumpImg, Accent(), 0.3, 0.8);
            }

            // The host's phase travels with the snapshot. Inferring it from the table used to
            // read Dealing and Resolving as Attack, so a guest could click during the host's
            // animations and have every intent silently rejected.
            phase = (Phase)s.Phase;
            netMyMove = s.YourMove;

            // A snapshot can land between picking a card and playing it - a bot moving
            // elsewhere is enough. Carry the selection across by rank and suit, or the guest's
            // choice evaporates under them.
            selected.Clear();
            if (netMyMove && wasSelected.Count > 0 && players.Count > localSeat)
            {
                Dictionary<int, int> want = Multiset(wasSelected);
                foreach (Card c in players[localSeat].Hand)
                    if (Consume(want, Key(c))) selected.Add(c);
            }

            Render_All_Hands();
            Render_Table();
            Highlight();
            Update_Counts();

            // Resolving means a card is in flight. The host leaves its own label alone for the
            // duration, so hold ours too rather than flashing "WAITING FOR …" for half a second
            // between the card landing and the next real phase.
            Prompt(phase == Phase.Resolving ? endBnt_tb.Text : (s.Prompt ?? ""));
            modeTag.Text = "MULTIPLAYER  ·  SEAT " + (localSeat + 1);

            UpdateLayout();               // arrivals need their final position measured first
            Net_Animate(s, tableBefore, handBefore, roundEnded);

            if (s.Over && !netOverShown) Net_Over(s);
        }

        /// <summary>The host says the match is done. Show the guest its own result, not ours.</summary>
        void Net_Over(Snapshot_Dto s)
        {
            netOverShown = true;
            score = s.Score;

            Records_list rl = new Records_list();
            rl.AddRecord(s.Score);
            rl.Save();

            // Retry would mean re-dealing, and only the host can do that; both buttons leave.
            GameResult_Window gw = new GameResult_Window(s.Result == 0 ? 3 : s.Result, s.Score);
            gw.BackBtn_Pressed += Gm_BackBtn_Pressed;
            gw.RetryBtn_Pressed += Gm_BackBtn_Pressed;
            Window_Border.Child = gw;
        }

        // ---------------- client animation ----------------

        /// <summary>Fly in whatever this snapshot added that the last one did not have.</summary>
        void Net_Animate(Snapshot_Dto s, Dictionary<int, int> tableBefore,
                         Dictionary<int, int> handBefore, bool roundEnded)
        {
            List<Card> arrivals = new List<Card>();
            List<Point> origins = new List<Point>();

            foreach (Attack a in table)
            {
                if (!Consume(tableBefore, Key(a.Card)))
                {
                    arrivals.Add(a.Card);
                    origins.Add(Seat_Origin(s.Attacker));
                }
                if (a.Answer != null && !Consume(tableBefore, Key(a.Answer)))
                {
                    arrivals.Add(a.Answer);
                    origins.Add(Seat_Origin(s.Defender));
                }
            }

            for (int i = 0; i < arrivals.Count; i++)
            {
                Card c = arrivals[i];
                bool answered = table.Any(a => a.Answer == c);
                Fly_Card(c, origins[i], Card_Fx.Play, answered ? 34 : 52, () =>
                {
                    Point at = Centre_Of(c, FxField);
                    Card_Fx.Impact(FxField, at,
                        c.isTrump(trump) ? Accent() : answered ? Ok() : Cyan(),
                        c.Suit == Card_Suit.Joker ? 1.6 : answered ? 1.1 : 0.8);
                });
            }
            if (arrivals.Count > 0) Sound_CardPlaced();

            // Cards that appeared in our own hand were drawn, so they come off the deck. Not
            // after a round we lost, though - those arrived from the table and are already
            // being swept there by Sweep_Round.
            if (!roundEnded && players.Count > localSeat)
            {
                List<Card> drawn = players[localSeat].Hand.Where(c => !Consume(handBefore, Key(c))).ToList();
                if (drawn.Count > 0) Fly_Many(drawn, Point_Of(deckImg), 0.06, Card_Fx.Deal, () => { });
            }
        }

        /// <summary>The pile leaving the table: to the discard, or to whoever picked it up.</summary>
        void Sweep_Round(List<Card> pile, int defender, bool taken)
        {
            if (pile.Count == 0) return;

            Point where = Centre_Of(pile[0], FxField);
            Point target;

            if (taken)
            {
                Player d = defender >= 0 && defender < players.Count ? players[defender] : null;
                target = d?.Field != null ? Point_Of(d.Field) : Point_Of(hang_Img);
                Card_Fx.Impact(FxField, where, Bad(), 1.7);
                Card_Fx.FloatText(FxField, where,
                    (Is_Local(defender) ? "YOU TAKE " : (d?.Name ?? "TAKEN") + " TAKES ") + pile.Count,
                    Bad(), 21);
            }
            else
            {
                target = Point_Of(hang_Img);
                Card_Fx.Impact(FxField, where, Ok(), 1.7);
                Card_Fx.FloatText(FxField, where, "BEATEN", Ok(), 21);
            }

            Sweep_To(pile, target, () => { });
        }

        /// <summary>Middle of a seat's area, so a played card leaves its owner rather than a corner.</summary>
        Point Seat_Origin(int seat)
        {
            Panel f = seat >= 0 && seat < players.Count ? players[seat].Field : null;
            if (f == null) return Point_Of(deckImg);
            try
            {
                return f.TransformToVisual(SystemField)
                        .Transform(new Point(f.ActualWidth / 2 - 50, f.ActualHeight / 2 - 75));
            }
            catch (InvalidOperationException) { return Point_Of(deckImg); }
        }

        // Rank and suit identify a card across the wire; two jokers share a key, so these are
        // counted rather than set-tested.
        static int Key(Card c) => c.Index * 8 + c.Suit;

        static Dictionary<int, int> Multiset(IEnumerable<int> keys)
        {
            Dictionary<int, int> m = new Dictionary<int, int>();
            foreach (int k in keys)
            {
                m.TryGetValue(k, out int n);
                m[k] = n + 1;
            }
            return m;
        }

        /// <summary>True if the board already showed this card; false means it is new.</summary>
        static bool Consume(Dictionary<int, int> m, int key)
        {
            if (m.TryGetValue(key, out int n) && n > 0) { m[key] = n - 1; return true; }
            return false;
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
            int[] keys = cards.Where(c => players[localSeat].Hand.Contains(c)).Select(Key).ToArray();
            if (keys.Length == 0) return true;
            netClient.Send_Attack(keys);
            selected.Clear();
            Render_Hand(players[localSeat]);
            Prompt("SENT…");
            return true;
        }

        bool Send_Intent_Beat(int attackIndex, Card answer)
        {
            if (!Joining) return false;
            if (!players[localSeat].Hand.Contains(answer)) return true;
            netClient.Send_Beat(attackIndex, Key(answer));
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
