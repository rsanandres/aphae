using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>
    /// The card that asks what to do with the tape. What it says is likely is
    /// read from the same chances and the same picks the outcome will use, and
    /// nothing is drawn from the episode's random numbers to say it.
    /// </summary>
    sealed class EpisodeForecast
    {
        readonly Episode _episode;

        public EpisodeForecast(Episode episode) => _episode = episode;

        EpisodeWords Words => _episode.Words;
        EpisodeFallout Fallout => _episode.Fallout;
        string Known(string key) => _episode.WasKnown ? "known_" + key : key;

        public EpisodeCard Card()
        {
            var admission = new EpisodeRecord { Kind = RecordKind.Admission, Who = _episode.Owner, Minutes = _episode.Tape.Minutes, Confession = _episode.Tape };
            return new EpisodeCard
            {
                Kind = EpisodeCardKind.Choice,
                Who = _episode.Owner,
                Heading = Words.Say(Known("choice_heading")),
                Small = EpisodeData.Time(_episode.Now),
                Lines = new[]
                {
                    // The player heard this in the booth. Nobody in the cast is shown reading it.
                    new EpisodeLine(_episode.Tape.Text, new[] { admission }, _episode.Owner),
                    new EpisodeLine(WhoKnows(), new[] { admission }),
                },
                Options = new[]
                {
                    new EpisodeOption(Words.Say(Known("air_label")), AirLikely()),
                    new EpisodeOption(Words.Say(Known("bury_label")), BuryLikely()),
                    new EpisodeOption(Words.Say(Known("warn_label")), WarnLikely()),
                },
            };
        }

        string WhoKnows()
        {
            if (_episode.WasKnown)
            {
                var leak = Fallout.LetOutBy();
                return Words.With("other", leak).Say(leak == _episode.Owner ? "known_by_owner" : "known_by_cast");
            }
            var knowers = Fallout.Knowers();
            return knowers.Count == 0 ? Words.Say("knows_nobody")
                : Words.With("names", EpisodeWords.Names(knowers)).Say(knowers.Count == 1 ? "knows_one" : "knows_some");
        }

        internal string AirLikely()
        {
            var kind = new List<AgentSim>();
            var unkind = new List<AgentSim>();
            float probably = Fallout.SidesNow.probably;
            foreach (var other in Fallout.Others())
            {
                float chance = Fallout.KindChance(other);
                if (chance >= probably) kind.Add(other);
                else if (chance <= 1f - probably) unkind.Add(other);
            }
            string text = Words.Say(Known("air_body"));
            if (kind.Count > 0)
                text += " " + Words.With("names", EpisodeWords.Names(kind)).Say("air_kind");
            if (unkind.Count > 0)
                text += " " + Words.With("names", EpisodeWords.Names(unkind)).Say("air_unkind");
            return kind.Count + unkind.Count > 0 ? text : text + " " + Words.Say("air_unsure");
        }

        internal string BuryLikely()
        {
            string text = Words.Say(Known("bury_body"));
            if (!_episode.WasKnown)
            {
                var next = Fallout.NextToTell();
                bool last = Fallout.Knowers().Count == Secrets.ExposureCount - 1;
                if (next != null)
                    text += " " + Words.With("other", next).Say(last ? "bury_tells_last" : "bury_tells");
            }
            var asks = Fallout.WouldAsk();
            return asks == null ? text : text + " " + Words.With("other", asks).Say(Fallout.AskChance() >= _episode.Data.bury.probably ? "bury_asks_probably" : "bury_asks_might");
        }

        internal string WarnLikely()
        {
            var chances = Fallout.WarnChances();
            var n = _episode.Data.warn;
            var order = new List<int> { 0, 1, 2 };
            order.Sort((a, b) => chances[a] != chances[b] ? chances[b].CompareTo(chances[a]) : a.CompareTo(b));
            string text = Words.Say(Known("warn_body"));
            foreach (int i in order)
            {
                if (chances[i] < n.might)
                    continue;
                string how = chances[i] >= n.probably ? "probably" : "might";
                text += " " + Words.With("other", Fallout.WouldBlame()).Say($"{Kind(i)}_{how}");
            }
            return text;
        }

        string Kind(int answer)
        {
            switch ((WarnAnswer)answer)
            {
                case WarnAnswer.Tell: return Known("warn_tell");
                case WarnAnswer.Quiet: return "warn_quiet";
                default:
                    // Why that person: it has to be the true reason.
                    int knowers = Fallout.Knowers().Count;
                    return _episode.WasKnown ? "warn_blame_known" : knowers == 0 ? "warn_blame_nobody" : knowers == 1 ? "warn_blame_one" : "warn_blame_some";
            }
        }
    }
}
