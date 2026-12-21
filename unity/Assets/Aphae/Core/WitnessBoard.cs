using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>A disposable reading of the current place's evidence. Never saved.</summary>
    public sealed class WitnessBoard
    {
        public enum Tie { Friends, Rivals, Crush, Told }

        public sealed class Link
        {
            public Tie Style { get; }
            public WitnessBeat Moment { get; }
            public bool Directed => Style == Tie.Told || Style == Tie.Crush;

            internal Link(Tie style, WitnessBeat moment)
            {
                Style = style;
                Moment = moment;
            }

            // A tape notification names two people. Never repeat even the lead-in
            // to a private telling or resolve the underlying secret.
            public string Evidence => Style == Tie.Told && Moment.Kind != "rumour_pass"
                ? $"{CastNames.Of(Moment.Who)} told {CastNames.Of(Moment.Other)}."
                : Moment.ObservedLine;
        }

        public IReadOnlyList<Link> Links { get; }
        public int Revelations { get; }

        public WitnessBoard(WitnessLog log, IReadOnlyCollection<string> cast)
        {
            var present = new HashSet<string>(cast);
            var links = new List<Link>();
            var seen = new HashSet<(Tie, string, string)>();
            var beats = log.Beats;
            // Latest evidence first. A second telling in the opposite direction
            // is different. A row seen from the other side is the same pair.
            for (int i = beats.Count - 1; i >= 0; i--)
            {
                var beat = beats[i];
                if (beat.Kind == "reveal" && beat.PublicAt.HasValue && present.Contains(beat.Who))
                    Revelations++;
                if (!beat.Observed || beat.Who == beat.Other || !present.Contains(beat.Who) ||
                    !present.Contains(beat.Other))
                    continue;
                var style = Read(beat);
                if (!style.HasValue)
                    continue;
                var link = new Link(style.Value, beat);
                string a = beat.Who, b = beat.Other;
                if (!link.Directed && string.CompareOrdinal(a, b) > 0)
                    (a, b) = (b, a);
                if (seen.Add((link.Style, a, b)))
                    links.Add(link);
            }
            Links = links;
        }

        // These are moments, never predictions of how the cast feels. A joke
        // may be ordinary small talk. Praise and grumbling mention a third
        // party but do not establish a named handoff or a tie to the listener.
        static Tie? Read(WitnessBeat beat)
        {
            switch (beat.Kind)
            {
                case "kind": return Tie.Friends;
                case "row": return Tie.Rivals;
                case "side_kind":
                    if (beat.ObservedLine == $"I have a crush on {CastNames.Of(beat.Other)}! Is that allowed?")
                        return Tie.Crush;
                    break;
                // Legacy "confide" can also mean an attempt which ended with
                // "I already know". Only a named notification proves the handoff.
                case "confide_told": case "told": case "out": case "out_own": case "rumour_pass":
                    return Tie.Told;
            }
            return null;
        }
    }
}
