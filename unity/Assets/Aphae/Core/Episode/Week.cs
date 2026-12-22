using System;
using System.Collections.Generic;
using System.Linq;

namespace Aphae.Core
{
    /// <summary>Only final, watched cuts. Each frame points into the same witness log, even after a move.</summary>
    public sealed class Broadcast
    {
        public string Venue { get; internal set; }
        public string Blankets { get; internal set; }
        public string Keyholes { get; internal set; }
        internal int[] Frames;

        public WitnessBeat At(WitnessLog log, int index)
        {
            var beat = log.Find(Frames[index]);
            if (beat?.PublicAt == null || beat.Kind == "whisper" || beat.Kind == "reveal")
                return null;
            return beat.Observed || beat.Still > 0 || beat.Kind == "intro" ? beat : null;
        }

        internal bool IsSound => Frames.Length == EpisodeCut.Places;
    }

    public sealed partial class Episode
    {
        public const int Days = 3;
        bool _broadcasting;
        public IReadOnlyList<Broadcast> Week => Sim.Witnesses.Broadcasts;

        public CutData CutRules => _cutData;

        public bool PrivateClip(FootageClip clip) => CutMorning.SecretIn(this, clip)?.Exposed == false;

        public List<CutMark> TrustCosts() =>
            (Cut.due > 0 ? Cut.marks : CutMorning.Marks(this, _cutData, Cut)).FindAll(m => m.about == "");

        public string Objection(CutMark mark) => Words.VoiceLine(mark.who, mark.why == "booth" ? "cut_booth" : "cut_worst");

        // One speaker, the person the player chose to close on. The saved
        // observation supplies both identity and tone, even on a skipped intro.
        public (WitnessBeat beat, string line, bool turns) Reply()
        {
            var beat = Phase == EpisodePhase.Night
                ? Sim.Witnesses.Find(Cut.At(EpisodeCut.Places - 1).beatId)
                : Week.LastOrDefault()?.At(Sim.Witnesses, EpisodeCut.Places - 1);
            if (beat == null) return (null, "", false);
            string voice;
            switch (beat.Kind)
            {
                case "confession": case "booth_sore": case "booth_warm":
                    voice = "booth";
                    break;
                case "cold": case "row": case "accuse": case "side_unkind": case "visit_unkind":
                case "told": case "out": case "rumour": case "grumble": case "left_out":
                case "refusal": case "confront": case "sat_cold": case "last_word_down":
                    voice = "rough";
                    break;
                case "kind": case "side_kind": case "visit_kind": case "praise": case "thanks":
                case "star": case "made_up": case "last_word_up":
                    voice = "kind";
                    break;
                case "answer_air": case "answer_bury": case "answer_warn":
                    voice = beat.Kind;
                    break;
                case "intro":
                    voice = "intro";
                    break;
                default:
                    voice = beat.Still > 0 ? "action" : "closing";
                    break;
            }
            // A fixed line per voice. Opening a card again must not draw a number.
            return (beat, Words.VoiceLine(beat.Who, "screen_" + voice), voice == "booth" || voice == "rough");
        }

        // Count the actual grades, without scoring the cut a second time.
        public (string title, int blankets, int keyholes) Verdict()
        {
            int blankets = Week.Count(b => b.Blankets == "A" || b.Blankets == "B");
            int keyholes = Week.Count(b => b.Keyholes == "A" || b.Keyholes == "B");
            string title = blankets >= 2
                ? keyholes >= 2 ? "A hit with both crowds" : "A favourite with the Blankets"
                : keyholes >= 2 ? "A favourite with the Keyholes" : "A tough week for ratings";
            return (title, blankets, keyholes);
        }

        /// <summary>Commit the current edit to the run. Previewing grades never publishes a frame.</summary>
        public void BroadcastCut()
        {
            if (Week.Count >= Days) return;
            if (Card?.Kind == EpisodeCardKind.Cut && _cutRoom.Screen())
                Card = _cutRoom.Grades(); // No preview or save point before committing.
            if (Card?.Kind != EpisodeCardKind.Grades) return;
            _broadcasting = true;
            KeepWatching();
        }

        void Screening()
        {
            Phase = EpisodePhase.Screening;
            Show(new EpisodeCard { Options = Array.Empty<EpisodeOption>(), Kind = EpisodeCardKind.LastTime });
        }

        public void ShowWeek()
        {
            if (Phase == EpisodePhase.Screening)
                Show(new EpisodeCard { Options = Array.Empty<EpisodeOption>(), Kind = EpisodeCardKind.Week });
        }

        public void ReviewScreening()
        {
            if (Card?.Kind == EpisodeCardKind.Week && Week.Count < Days) Screening();
            else if (Week.Count == Days && (Card?.Kind == EpisodeCardKind.Week || Card?.Kind == EpisodeCardKind.LastTime))
                Show(new EpisodeCard { Options = Array.Empty<EpisodeOption>(), Kind = EpisodeCardKind.Verdict });
        }

        public Episode NextDay(PlayableSetDefinition set)
        {
            if ((Card?.Kind != EpisodeCardKind.Week && Card?.Kind != EpisodeCardKind.LastTime) || Week.Count >= Days || set == null ||
                !Sim.Agents.Select(a => a.Id).OrderBy(id => id).SequenceEqual(set.spawns.Select(s => s.id).OrderBy(id => id)))
                return null;

            // One detached graph preserves reference identity between memories,
            // secrets and witness beats without leaving mutable links to yesterday.
            var place = new SavedGame.PlayedPlace(Sim.SetId, Sim);
            var past = SavedGame.Read(SavedGame.Write(place.Id, Sim.Seed, new[] { place })).Sim;
            var next = Stage(set, unchecked(Sim.Seed + 7919));
            next.Clock.StartDay(past.Clock.Day);
            next.Witnesses = past.Witnesses;
            next.Secrets.CarryFrom(past.Secrets);
            foreach (var agent in next.Agents)
            {
                var before = past.Agents.Single(a => a.Id == agent.Id);
                agent.Memories = before.Memories;
                agent.Relationships = before.Relationships;
                next.Producer.CarryStanding(agent, past.Producer, before);
            }
            var episode = new Episode(next);
            episode.SkipOpening();
            return episode;
        }
    }
}
