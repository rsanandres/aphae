using System;
using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>One card on the wall.</summary>
    public sealed class Card
    {
        /// <summary>Which of the wall's cards it is, from 0. A view draws the same one wherever it hangs.</summary>
        public int Number { get; internal set; }
        /// <summary>Who pinned it, by id.</summary>
        public string Owner { get; internal set; }
        /// <summary>Where it hangs, from 0 at the top left.</summary>
        public int Place { get; internal set; }
        /// <summary>Where its owner pinned it.</summary>
        public int Home { get; internal set; }
        /// <summary>Who moved it from there, by id, or null when it is where it was pinned.</summary>
        public string MovedBy { get; internal set; }
        /// <summary>Its owner has seen that it was moved.</summary>
        internal bool Noticed;
        /// <summary>What its owner holds against whoever moved it, or null.</summary>
        internal Memory Grudge;
    }

    /// <summary>
    /// The cards on the Story room's wall. There are twelve places, and nobody
    /// has more than two cards up, so with a cast of five it never fills up.
    /// </summary>
    public sealed class CardWall
    {
        public const int Places = 12;
        public const int MostEach = 2;

        readonly List<Card> _cards = new List<Card>();

        /// <summary>Oldest first.</summary>
        public IReadOnlyList<Card> All => _cards;

        public Card At(int place) => _cards.Find(card => card.Place == place);
        public bool IsFree(int place) => At(place) == null;

        int FreePlace(System.Random rng)
        {
            var free = new List<int>();
            for (int i = 0; i < Places; i++)
                if (IsFree(i))
                    free.Add(i);
            return free.Count > 0 ? free[rng.Next(free.Count)] : -1;
        }

        /// <summary>A new card in a free place, or null when there is none.</summary>
        internal Card Pin(string owner, System.Random rng)
        {
            int place = FreePlace(rng);
            if (place < 0)
                return null;
            int number = 0;
            while (_cards.Exists(card => card.Number == number))
                number++;
            var pinned = new Card { Number = number, Owner = owner, Place = place, Home = place };
            _cards.Add(pinned);
            return pinned;
        }

        /// <summary>The one to take down before this person pins another, or null while they have room for one more.</summary>
        internal Card OldestOver(string owner) =>
            _cards.FindAll(card => card.Owner == owner).Count >= MostEach ? _cards.Find(card => card.Owner == owner) : null;

        internal void TakeDown(Card card) => _cards.Remove(card);

        /// <summary>To a free place, by somebody else than its owner. False when there is none.</summary>
        internal bool Move(Card card, string by, System.Random rng)
        {
            int place = FreePlace(rng);
            if (place < 0 || by == card.Owner)
                return false;
            card.Place = place;
            card.MovedBy = by;
            card.Noticed = false;
            return true;
        }

        internal void PutBack(Card card)
        {
            card.Place = card.Home;
            card.MovedBy = null;
            card.Noticed = false;
        }

        /// <summary>One of the cards that suit, or null. Draws a number only when there is a choice to make.</summary>
        internal Card Pick(System.Random rng, Predicate<Card> suits)
        {
            var those = _cards.FindAll(suits);
            return those.Count > 0 ? those[rng.Next(those.Count)] : null;
        }

        /// <summary>Somebody's card that was moved and that they have not seen yet, or null.</summary>
        internal Card Missing(string owner) => _cards.Find(card => card.Owner == owner && card.MovedBy != null && !card.Noticed);
    }
}
