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
                // The owner is always the third to tell it before the choice, so look for anyone else who did.
                foreach (var telling in _episode.Tape.Secret.Tellings)
                    if (telling.From != _episode.Owner.Id)
                        return Words.With("who", _episode.Agent(telling.From)).With("other", _episode.Agent(telling.To)).Say("known_by_other");
                return Words.Say("known_by_owner");
            }
            var knowers = Fallout.Knowers();
            var second = knowers.FindAll(agent => Fallout.Spread.TellerTo(agent) != null);
            if (second.Count > 0)
            {
                string text = Words.With("names", EpisodeWords.Names(knowers.FindAll(agent => !second.Contains(agent)))).Say(knowers.Count - second.Count == 1 ? "knows_told" : "knows_some");
                foreach (var agent in second)
                    text += " " + Words.With("other", agent).With("who", Fallout.Spread.TellerTo(agent)).Say("knows_from");
                return text + " " + Words.Say("knows_unaware");
            }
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
                text += " " + Words.With("names", EpisodeWords.Names(unkind)).Say(kind.Count > 0 ? "air_unkind" : "air_unkind_only"); // on its own it has to say what they wouldn't do
            if (kind.Count + unkind.Count == 0)
                text += " " + Words.Say("air_unsure");
            return text + AirAfterTheMoves(kind, unkind);
        }

        // Whoever one of the player's moves has shifted enough, from the same chances. It never contradicts the sentence before it.
        string AirAfterTheMoves(List<AgentSim> kind, List<AgentSim> unkind)
        {
            var groups = new Dictionary<string, List<AgentSim>>();
            string strongest = null;
            float most = 0f;
            foreach (var other in Fallout.Others())
            {
                float shift = Fallout.KindChance(other) - Fallout.KindChance(other, EpisodeFallout.IsFromMove);
                if (System.Math.Abs(shift) < _episode.Data.moves.mention || (shift < 0f ? kind : unkind).Contains(other))
                    continue;
                var memory = other.Memories.Strongest(_episode.Now, m => m.Who == _episode.Owner.Id && EpisodeFallout.IsFromMove(m) && m.Strength > 0f == shift > 0f);
                string key = shift > 0f ? "air_move_for" : memory.Kind == MemoryKind.ProducerRumour || memory.Kind == MemoryKind.ProducerPassed ? "air_move_rumour" : "air_move_against";
                if (!groups.TryGetValue(key, out var group))
                    groups[key] = group = new List<AgentSim>();
                group.Add(other);
                if (System.Math.Abs(shift) > most)
                {
                    most = System.Math.Abs(shift);
                    strongest = key;
                }
            }
            return strongest == null ? "" : " " + Words.With("names", EpisodeWords.Names(groups[strongest])).Say(strongest);
        }

        internal string BuryLikely()
        {
            string text = Words.Say(Known("bury_body"));
            if (!_episode.WasKnown)
            {
                var next = Fallout.NextToTell();
                bool last = Fallout.Knowers().Count == Secrets.ExposureCount - 1;
                if (next != null)
                    text += " " + Words.With("other", next).Say(Fallout.Spread.HeardItUnknown(next) ? "bury_tells_heard" : last ? "bury_tells_last" : "bury_tells");
            }
            var passes = Fallout.Spread.WouldPassOn();
            if (passes != null)
                text += " " + Words.With("other", passes).Say("bury_passes");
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
                    // Why that person: it has to be the true reason. A move seldom decides anything here, so
                    // where one did pick the person, the card only says who.
                    int knowers = Fallout.KnownToOwner().Count;
                    if (!_episode.WasKnown && knowers > 1 && Fallout.WouldBlame() != Fallout.WouldBlame(EpisodeFallout.IsFromMove))
                        return "warn_blame_plain";
                    return _episode.WasKnown ? "warn_blame_known" : knowers == 0 ? "warn_blame_nobody" : knowers == 1 ? "warn_blame_one" : "warn_blame_some";
            }
        }
    }
}
