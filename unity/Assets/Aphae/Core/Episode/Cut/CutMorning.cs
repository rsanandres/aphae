using System;
using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>
    /// The morning after a cut: the cast watches it. Somebody seen at their
    /// worst, or whose words from the booth were used, holds it against the
    /// producer for a while. Somebody who was talked about knows who did it.
    /// A booth secret that was still in is out, the way the game always lets
    /// one out. One cause leaves one memory.
    /// </summary>
    static class CutMorning
    {
        const string Booth = "booth", Worst = "worst", HeardBad = "heardBad", HeardGood = "heardGood", Leaked = "leaked";

        // By when it was said: one person can have had two secrets about the same other person.
        static Secret SecretIn(Episode episode, FootageClip clip)
        {
            if (clip.kind == "confession")
                foreach (var confession in episode.Sim.Secrets.Admissions)
                    if (confession.Agent.Id == clip.who && confession.Minutes == clip.minutes)
                        return confession.Secret;
            return null;
        }

        /// <summary>The picked moments in which somebody says a secret that is still in.</summary>
        public static List<FootageClip> SecretsItLetsOut(Episode episode, EpisodeCut cut)
        {
            var clips = new List<FootageClip>();
            for (int i = 0; i < EpisodeCut.Places; i++)
                if (cut.At(i) != null && SecretIn(episode, cut.At(i))?.Exposed == false)
                    clips.Add(cut.At(i));
            return clips;
        }

        /// <summary>What each of them will take from it. Nobody holds more than one thing against the producer, or against the same person.</summary>
        public static List<CutMark> Marks(Episode episode, CutData data, EpisodeCut cut)
        {
            var marks = new List<CutMark>();
            void Mark(string who, string why, FootageClip clip, string about = "")
            {
                if (who == "" || who == about)
                    return;
                var already = marks.Find(mark => mark.who == who && mark.about == about);
                if (already == null)
                    marks.Add(new CutMark { who = who, why = why, about = about, clip = clip.id });
                else if (Math.Abs(Strength(data, why)) > Math.Abs(Strength(data, already.why)))
                {
                    already.why = why;
                    already.clip = clip.id;
                }
            }
            var letOut = SecretsItLetsOut(episode, cut).ConvertAll(clip => SecretIn(episode, clip));
            for (int i = 0; i < EpisodeCut.Places; i++)
            {
                var clip = cut.At(i);
                var kind = data.Of(clip.kind);
                // Whoever heard their tape played to everyone has held that against the producer since.
                if (kind.booth && !(episode.Choice == EpisodeChoice.Air && SecretIn(episode, clip) is Secret said && said == episode.Tape.Secret))
                    Mark(clip.who, Booth, clip);
                // Whoever passed on what this very cut lets out is ashamed of that, and it is the same thing.
                if (kind.worst && !(clip.secret != "" && letOut.Contains(episode.Tape?.Secret)))
                    Mark(clip.who, Worst, clip);
                if (kind.heardBad) Mark(clip.about, HeardBad, clip, clip.who);
                if (kind.heardGood) Mark(clip.about, HeardGood, clip, clip.who);
                // The owner sees who it was, if they did not know.
                if ((clip.kind == "told" || clip.kind == "out") && clip.who != clip.about && !episode.OwnerKnowsWhoTold(clip.who))
                    Mark(clip.about, Leaked, clip, clip.who);
            }
            return marks;
        }

        static float Strength(CutData data, string why) => why == Booth ? data.mind.booth : why == Worst ? data.mind.worst : why == HeardBad ? data.mind.heardBad : why == Leaked ? data.mind.leaked : data.mind.heardGood;

        /// <summary>They have watched it. Gives who has something to say about it, and what.</summary>
        public static List<(AgentSim who, string line)> Watch(Episode episode, CutData data, EpisodeCut cut)
        {
            var sim = episode.Sim;
            foreach (var clip in SecretsItLetsOut(episode, cut))
                sim.Secrets.Air(SecretIn(episode, clip));

            var said = new List<(AgentSim, string)>();
            foreach (var mark in cut.marks)
            {
                var who = episode.Agent(mark.who);
                var clip = cut.Clip(mark.clip);
                if (mark.about == "")
                {
                    bool booth = mark.why == Booth;
                    sim.Producer?.Mind(who, booth ? data.mind.booth : data.mind.worst, booth ? data.mind.boothTrust : data.mind.worstTrust);
                    said.Add((who, episode.Words.Say(who, booth ? "cut_booth" : "cut_worst")));
                    continue;
                }
                var about = episode.Agent(mark.about);
                if (mark.why == Leaked)
                {
                    if (!HoldsALeakAgainst(who, about, clip.secret))
                        SocialMemory.Remember(sim, who, about, MemoryKind.LeakedMine, data.mind.leaked, over: episode.Tape.Secret);
                }
                else
                {
                    SocialMemory.Remember(sim, who, about, MemoryKind.HeardOnScreen, mark.why == HeardBad ? data.mind.heardBad : data.mind.heardGood);
                    if (mark.why == HeardBad && !said.Exists(s => s.Item1 == who))
                        said.Add((who, episode.Words.With("other", about).Say(who, "cut_heard")));
                }
            }
            cut.watched = true;
            return said;
        }

        static bool HoldsALeakAgainst(AgentSim who, AgentSim about, string secret)
        {
            foreach (var memory in who.Memories.All)
                if (memory.Kind == MemoryKind.LeakedMine && memory.Who == about.Id && memory.Over?.Id == secret)
                    return true;
            return false;
        }
    }
}
