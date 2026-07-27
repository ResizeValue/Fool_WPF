using System;

namespace Fool_WPF
{
    enum Difficulty
    {
        Easy = 0,
        Medium = 1,
        Hard = 2,
        VeryHard = 3
    }

    /// <summary>
    /// Everything chosen on the pre-game panel. Passed to Game_Window instead of the old
    /// parameterless "always 2 players, always 36 cards" constructor.
    /// </summary>
    class Game_Setup
    {
        public int DeckSize = 36;      // 36 or 54 (54 = full 52 plus two jokers)
        public int PlayerCount = 2;    // 2..4, seat 0 is always the human
        public Difficulty Level = Difficulty.Medium;

        public bool HasJokers => DeckSize >= 54;

        /// <summary>
        /// Lowest rank index in play. Ranks are indexed 0..12 = 2,3,4,5,6,7,8,9,10,J,Q,K,A,
        /// so a 36 card deck starts at the six.
        /// </summary>
        public int LowestRank => DeckSize >= 52 ? 0 : Card_Rank.Six;

        public static string Name(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Easy: return "EASY";
                case Difficulty.Medium: return "MEDIUM";
                case Difficulty.Hard: return "HARD";
                default: return "VERY HARD";
            }
        }

        public static string Blurb(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Easy:
                    return "Plays a random legal card and gives up its trumps freely.";
                case Difficulty.Medium:
                    return "Always plays its lowest legal card. Spends trumps only when it must.";
                case Difficulty.Hard:
                    return "Holds trumps back, remembers what has been played, and piles on when you are weak.";
                default:
                    return "Counts the deck, hoards high trumps for the endgame, and refuses to overspend on cheap attacks.";
            }
        }

        public static Difficulty Parse(string s)
        {
            if (String.IsNullOrEmpty(s)) return Difficulty.Medium;
            switch (s.Trim().ToUpperInvariant())
            {
                case "EASY": return Difficulty.Easy;
                case "HARD": return Difficulty.Hard;
                case "VERYHARD":
                case "VERY HARD": return Difficulty.VeryHard;
                default: return Difficulty.Medium;
            }
        }

        public static string Store(Difficulty d)
        {
            return d == Difficulty.VeryHard ? "VeryHard" : Name(d).Substring(0, 1) + Name(d).Substring(1).ToLowerInvariant();
        }
    }

    /// <summary>Rank indices. 0..12 = 2..A, plus the joker which sits outside the normal ranks.</summary>
    static class Card_Rank
    {
        public const int Two = 0;
        public const int Six = 4;
        public const int Eight = 6;
        public const int Ten = 8;
        public const int Jack = 9;
        public const int Queen = 10;
        public const int King = 11;
        public const int Ace = 12;
        public const int Joker = 13;

        public const int Count = 13;

        static readonly string[] Labels =
            { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A", "JOKER" };

        public static string Label(int index)
        {
            return index >= 0 && index < Labels.Length ? Labels[index] : "?";
        }
    }

    /// <summary>Suit indices, unchanged from the original art so old saves still resolve.</summary>
    static class Card_Suit
    {
        public const int Diamonds = 0;
        public const int Clubs = 1;
        public const int Hearts = 2;
        public const int Spades = 3;
        public const int Joker = 4;

        public const int Count = 4;

        public static bool IsRed(int suit) => suit == Diamonds || suit == Hearts;
    }
}
