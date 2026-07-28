using System.Collections.Generic;
using System.Windows.Controls;

namespace Fool_WPF
{
    /// <summary>
    /// One seat at the table. Seat 0 is always the human; the rest are driven by Fool_Ai.
    /// Replaces the old pair of hand / Enem_hand lists.
    /// </summary>
    class Player
    {
        public string Name;
        public int Seat;

        /// <summary>This machine's own player — the one whose hand is face up.</summary>
        public bool IsHuman;

        /// <summary>Driven by Fool_Ai. A seat is either local, remote or a bot.</summary>
        public bool IsBot = true;

        /// <summary>A human on another machine; the host waits for their input.</summary>
        public bool IsRemote;

        public List<Card> Hand = new List<Card>();

        /// <summary>Canvas this player's cards are laid out on.</summary>
        public Canvas Field;

        /// <summary>Cards this player is part way through playing, held during the animation.</summary>
        public List<Card> Pending = new List<Card>();

        /// <summary>True once the player has run out of cards with the deck exhausted.</summary>
        public bool Finished;

        /// <summary>Points earned this match. Kept per seat so a guest is scored on its own play.</summary>
        public int Score;

        public bool StillIn => !Finished;

        public Player(int seat, bool human, string name)
        {
            Seat = seat;
            IsHuman = human;
            Name = name;
        }

        public override string ToString() => Name;
    }

    /// <summary>
    /// One attack on the table and the card that answered it, if any. The original tracked this
    /// as two loosely-coupled lists (table / temp_table) which made "which card beats which"
    /// ambiguous; pairing them explicitly removes a whole class of bugs.
    /// </summary>
    class Attack
    {
        public Card Card;
        public Card Answer;
        public int Column;

        public Attack(Card card, int column)
        {
            Card = card;
            Column = column;
        }

        public bool Beaten => Answer != null;
    }
}
