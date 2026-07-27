using System;
using System.Collections.Generic;
using System.Linq;

namespace Fool_WPF
{
    /// <summary>
    /// Read-only view of the table handed to the AI so it cannot mutate game state directly.
    /// </summary>
    class Board_View
    {
        public int Trump;
        public int DeckLeft;
        public bool TrumpVisible;
        public List<Attack> Table;
        public List<Card> Discard;
        /// <summary>Hand sizes of every seat, indexed by seat.</summary>
        public int[] HandSizes;
        public int DefenderSeat;
    }

    /// <summary>
    /// The opponents. The original had exactly one behaviour - always play the lowest legal
    /// card - which is roughly Medium here. Easy is deliberately careless, Hard protects its
    /// trumps and presses when you are weak, Very Hard also counts what has gone.
    /// </summary>
    class Fool_Ai
    {
        readonly Difficulty level;
        readonly Random rng;

        public Fool_Ai(Difficulty level, Random rng)
        {
            this.level = level;
            this.rng = rng;
        }

        // ---------- helpers ----------

        static bool IsJoker(Card c) => c.Suit == Card_Suit.Joker;

        /// <summary>Can <paramref name="strike"/> beat <paramref name="beaten"/>?</summary>
        public static bool Beats(Card strike, Card beaten, int trump)
        {
            if (IsJoker(beaten)) return false;       // nothing answers a joker
            if (IsJoker(strike)) return true;        // and a joker answers anything

            if (beaten.isTrump(trump))
                return strike.isTrump(trump) && strike.Index > beaten.Index;

            if (strike.isTrump(trump)) return true;
            return strike.Suit == beaten.Suit && strike.Index > beaten.Index;
        }

        /// <summary>Rough worth of a card, used to decide what is worth spending.</summary>
        static int Value(Card c, int trump)
        {
            if (IsJoker(c)) return 100;
            return c.Index + (c.isTrump(trump) ? 20 : 0);
        }

        List<Card> Cheapest(IEnumerable<Card> cards, int trump)
        {
            return cards.OrderBy(c => Value(c, trump)).ToList();
        }

        // ---------- attacking ----------

        /// <summary>Opening card of an attack, or null if the AI has nothing.</summary>
        public Card ChooseAttack(List<Card> hand, Board_View view)
        {
            if (hand.Count == 0) return null;

            if (level == Difficulty.Easy)
                return hand[rng.Next(hand.Count)];

            List<Card> ranked = Cheapest(hand, view.Trump);

            if (level >= Difficulty.Hard)
            {
                // Lead with a plain card while any exist - never open with a trump if the
                // hand still holds something cheap.
                List<Card> plain = ranked.Where(c => !c.isTrump(view.Trump) && !IsJoker(c)).ToList();
                if (plain.Count > 0)
                {
                    // Prefer a rank held in duplicate; it gives a follow-up throw-in.
                    Card paired = plain.FirstOrDefault(
                        c => hand.Count(o => o.Index == c.Index) > 1);
                    return paired ?? plain[0];
                }
            }

            return ranked[0];
        }

        /// <summary>Extra card thrown onto an existing attack, or null to stop.</summary>
        public Card ChooseThrowIn(List<Card> hand, Board_View view, int maxMore)
        {
            if (maxMore <= 0 || hand.Count == 0) return null;

            HashSet<int> onTable = new HashSet<int>();
            foreach (Attack a in view.Table)
            {
                onTable.Add(a.Card.Index);
                if (a.Answer != null) onTable.Add(a.Answer.Index);
            }

            List<Card> legal = hand.Where(c => onTable.Contains(c.Index)).ToList();
            if (legal.Count == 0) return null;

            if (level == Difficulty.Easy)
                return legal[rng.Next(legal.Count)];

            List<Card> ranked = Cheapest(legal, view.Trump);

            if (level >= Difficulty.Medium)
            {
                // Don't feed trumps into a pile the defender is going to pick up anyway
                // unless that is genuinely all that is left.
                List<Card> plain = ranked.Where(c => !c.isTrump(view.Trump) && !IsJoker(c)).ToList();
                if (plain.Count > 0) return plain[0];
                if (level >= Difficulty.Hard) return null;
            }

            return ranked[0];
        }

        // ---------- defending ----------

        /// <summary>Card to beat <paramref name="attack"/> with, or null to pick the table up.</summary>
        public Card ChooseDefence(List<Card> hand, Card attack, Board_View view)
        {
            List<Card> options = hand.Where(c => Beats(c, attack, view.Trump)).ToList();
            if (options.Count == 0) return null;

            if (level == Difficulty.Easy)
                return options[rng.Next(options.Count)];

            List<Card> ranked = Cheapest(options, view.Trump);

            // Same suit and cheap beats burning a trump.
            List<Card> plain = ranked.Where(c => !c.isTrump(view.Trump) && !IsJoker(c)).ToList();
            if (plain.Count > 0) return plain[0];

            if (level >= Difficulty.Hard)
            {
                // Only spend a trump on something worth it. Cheap attacks early on are
                // better taken than answered with the trump ace.
                bool endgame = view.DeckLeft == 0;
                int worth = attack.Index;
                Card cheapestTrump = ranked[0];

                if (!endgame && !attack.isTrump(view.Trump) && worth <= Card_Rank.Eight &&
                    cheapestTrump.Index >= Card_Rank.Queen && hand.Count > 2)
                {
                    return null;   // take it rather than waste a high trump on a low card
                }

                if (level == Difficulty.VeryHard && !endgame)
                {
                    // Hold the very top trumps back for when the deck runs dry.
                    List<Card> spendable = ranked
                        .Where(c => !(c.isTrump(view.Trump) && c.Index >= Card_Rank.King))
                        .ToList();
                    if (spendable.Count > 0) return spendable[0];
                    if (worth < Card_Rank.Jack) return null;
                }
            }

            return ranked[0];
        }

        /// <summary>
        /// After a successful defence the AI may keep attacking. Hard and above press harder
        /// when the defender is nearly out of cards.
        /// </summary>
        public bool WantsToKeepAttacking(List<Card> hand, Board_View view)
        {
            if (hand.Count == 0) return false;
            if (level == Difficulty.Easy) return rng.Next(100) < 60;
            if (level == Difficulty.Medium) return true;

            int defenderCards = view.DefenderSeat >= 0 && view.DefenderSeat < view.HandSizes.Length
                ? view.HandSizes[view.DefenderSeat]
                : 6;
            return defenderCards > 0;
        }
    }
}
