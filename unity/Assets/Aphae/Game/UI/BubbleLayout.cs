using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Finds room for speech bubbles that would cover each other. Each has a
    /// place it wants, over its speaker, and is moved as little as it can be:
    /// aside, up, or down if need be, with the bubbles in the same order from
    /// left to right as the speakers. One with nothing near it stays exactly
    /// where it wants to be. Places are the middle of a bubble's bottom edge,
    /// as the bubbles are anchored.
    ///
    /// An arrangement ("this one above that one, left of the other") is kept
    /// for as long as it works, and follows the speakers smoothly. Another
    /// replaces it only when it no longer fits or the other is clearly
    /// shorter, so nothing flips to and fro while people or the camera move a
    /// little, and a new line fits in around the ones being read.
    /// </summary>
    public sealed class BubbleLayout
    {
        /// <summary>Room made between two bubbles, in canvas units.</summary>
        public const float Gap = 4f;
        /// <summary>They are left as they are until there is less room than this.</summary>
        public const float LeastGap = 1f;
        /// <summary>Speakers closer together than this across the screen are neither left nor right of each other.</summary>
        public const float SameSpot = 6f;
        /// <summary>Bubbles closer than this must be in the order of their speakers.</summary>
        public const float Near = 24f;
        const float Slack = 6f;       // how much further apart before their order stops mattering again
        const float SwitchGain = 30f; // how much less moving another arrangement must take to replace this one
        const float DownCost = 2f;    // down is over the speaker's own face

        internal enum Way { Own, Before, After, Level }

        // How one bubble is placed: aside from one other, and above or below one other.
        internal struct Plan
        {
            public Way X, Y;
            public Item XOf, YOf;
        }

        public sealed class Item
        {
            /// <summary>Where the speaker is across the screen, before any clamping.</summary>
            public float SpeakerX;
            public Vector2 Wanted, Size;
            /// <summary>The answer.</summary>
            public Vector2 Place { get; internal set; }

            internal Plan Plan;
        }

        // The arrangement: who is placed first, each around the ones before.
        readonly List<Item> _order = new List<Item>();

        // The search for a new one.
        readonly List<Item> _trial = new List<Item>(), _bestOrder = new List<Item>();
        readonly List<(Plan plan, Vector2 place)> _bestPlans = new List<(Plan, Vector2)>();
        float _best;

        Rect _bounds;
        IReadOnlyList<Rect> _panels;

        /// <param name="bounds">What has to hold every bubble.</param>
        /// <param name="panels">Other things on screen. A bubble is not moved onto one.</param>
        public void Arrange(IReadOnlyList<Item> items, Rect bounds, IReadOnlyList<Rect> panels)
        {
            _bounds = bounds;
            _panels = panels;
            for (int i = _order.Count - 1; i >= 0; i--)
                if (!Has(items, _order[i]))
                    _order.RemoveAt(i);
            for (int i = 0; i < items.Count; i++)
                if (!_order.Contains(items[i]))
                {
                    items[i].Plan = default;
                    _order.Add(items[i]);
                }

            float cost = Follow();
            if (cost == 0f)
                return;
            // What there is now is what to beat. With no room in it at all, anything is better than
            // the bubbles over their speakers and over each other: that is more words than screen.
            if (cost == float.MaxValue)
                foreach (var item in _order)
                    item.Place = item.Wanted;
            Keep(_order);
            _best = cost - SwitchGain;
            _trial.Clear();
            Search(0f);
            _order.Clear();
            _order.AddRange(_bestOrder);
            for (int i = 0; i < _order.Count; i++)
                (_order[i].Plan, _order[i].Place) = _bestPlans[i];
        }

        void Keep(List<Item> order)
        {
            _bestOrder.Clear();
            _bestPlans.Clear();
            foreach (var item in order)
            {
                _bestOrder.Add(item);
                _bestPlans.Add((item.Plan, item.Place));
            }
        }

        static bool Has(IReadOnlyList<Item> items, Item item)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i] == item)
                    return true;
            return false;
        }

        // Place everyone by the arrangement there is, and say how much moving it takes.
        float Follow()
        {
            float cost = 0f;
            for (int i = 0; i < _order.Count; i++)
            {
                var item = _order[i];
                // With clear room again it goes home, whatever it was making way for.
                if (Fits(_order, i, item, item.Wanted, fresh: true))
                    item.Plan = default;
                bool stands = Before(i, item.Plan.XOf) && Before(i, item.Plan.YOf);
                if (stands)
                    item.Place = PlaceFor(item, item.Plan);
                if (!stands || !Fits(_order, i, item, item.Place, fresh: false))
                {
                    float least = Choose(_order, i, item);
                    if (least == float.MaxValue)
                        return least;
                }
                cost += Cost(item, item.Place);
            }
            return cost;
        }

        bool Before(int index, Item other)
        {
            if (other == null)
                return true;
            for (int i = 0; i < index; i++)
                if (_order[i] == other)
                    return true;
            return false;
        }

        // Every order of placing them, each taking the nearest place left. There are never more than a few.
        void Search(float cost)
        {
            if (cost >= _best)
                return;
            if (_trial.Count == _order.Count)
            {
                _best = cost;
                Keep(_trial);
                return;
            }
            for (int i = 0; i < _order.Count; i++)
            {
                var item = _order[i];
                if (_trial.Contains(item))
                    continue;
                float least = Choose(_trial, _trial.Count, item);
                if (least == float.MaxValue)
                    continue;
                _trial.Add(item);
                Search(cost + least);
                _trial.RemoveAt(_trial.Count - 1);
            }
        }

        // The nearest place for one bubble around the first few in a list. MaxValue if there is none.
        float Choose(List<Item> others, int count, Item item)
        {
            float best = float.MaxValue;
            Vector2 place = item.Wanted;
            Plan plan = default;
            for (int x = 0; x < 1 + count * 3; x++)
            {
                var tried = new Plan { X = x == 0 ? Way.Own : (Way)(1 + (x - 1) % 3), XOf = x == 0 ? null : others[(x - 1) / 3] };
                for (int y = 0; y < 1 + count * 2; y++)
                {
                    tried.Y = y == 0 ? Way.Own : (Way)(1 + (y - 1) % 2);
                    tried.YOf = y == 0 ? null : others[(y - 1) / 2];
                    Vector2 at = PlaceFor(item, tried);
                    float cost = Cost(item, at);
                    if (cost >= best || !Fits(others, count, item, at, fresh: true))
                        continue;
                    best = cost;
                    place = at;
                    plan = tried;
                }
            }
            item.Place = place;
            item.Plan = plan;
            return best;
        }

        static float Cost(Item item, Vector2 place)
        {
            Vector2 by = place - item.Wanted;
            return Mathf.Abs(by.x) + (by.y >= 0f ? by.y : -by.y * DownCost);
        }

        // As far as it takes to be clear of the other one, and no further, so it glides back as they part.
        Vector2 PlaceFor(Item item, Plan plan)
        {
            Vector2 place = item.Wanted;
            float half = item.Size.x * 0.5f;
            switch (plan.X)
            {
                case Way.Before: place.x = Mathf.Min(place.x, plan.XOf.Place.x - plan.XOf.Size.x * 0.5f - Gap - half); break;
                case Way.After: place.x = Mathf.Max(place.x, plan.XOf.Place.x + plan.XOf.Size.x * 0.5f + Gap + half); break;
                case Way.Level: place.x = plan.XOf.Place.x; break;
            }
            switch (plan.Y)
            {
                case Way.Before: place.y = Mathf.Min(place.y, plan.YOf.Place.y - Gap - item.Size.y); break;
                case Way.After: place.y = Mathf.Max(place.y, plan.YOf.Place.y + plan.YOf.Size.y + Gap); break;
            }
            place.x = Mathf.Clamp(place.x, _bounds.xMin + half, _bounds.xMax - half);
            place.y = Mathf.Clamp(place.y, _bounds.yMin, _bounds.yMax - item.Size.y);
            return place;
        }

        // A new place has to keep to the rules with room to spare. One in use may wear that room down
        // first, so a shake that small never makes it fail and come back.
        bool Fits(List<Item> others, int count, Item item, Vector2 place, bool fresh)
        {
            const float hair = 0.01f; // touching at exactly the gap is clear
            float gap = fresh ? Gap : LeastGap;
            float same = fresh ? SameSpot * 0.5f : SameSpot, near = fresh ? Near + Slack : Near;
            Rect rect = RectAt(item, place);
            for (int i = 0; i < count; i++)
            {
                var other = others[i];
                Rect theirs = RectAt(other, other.Place);
                if (Within(rect, theirs, gap - hair))
                    return false;
                float side = item.SpeakerX - other.SpeakerX, now = place.x - other.Place.x;
                bool swapped = side > same ? now < -hair : side < -same && now > hair;
                if (swapped && Within(rect, theirs, near))
                    return false;
            }
            for (int i = 0; i < _panels.Count; i++)
                if (Within(rect, _panels[i], 0f) && !Within(RectAt(item, item.Wanted), _panels[i], 0f))
                    return false;
            return true;
        }

        static Rect RectAt(Item item, Vector2 place) => new Rect(place.x - item.Size.x * 0.5f, place.y, item.Size.x, item.Size.y);

        static bool Within(Rect a, Rect b, float room) =>
            a.xMin < b.xMax + room && a.xMax > b.xMin - room && a.yMin < b.yMax + room && a.yMax > b.yMin - room;
    }
}
