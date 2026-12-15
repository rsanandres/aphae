using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>
    /// Not a check but a measurement, run by name: how a hundred episodes end
    /// with each of the three choices. The results are kept in
    /// unity/EPISODE_PACING.md.
    /// </summary>
    public class EpisodePacing
    {
        const int Seeds = 100;

        [Test, Explicit("a measurement; run it by name")]
        public void Measure()
        {
            foreach (int first in new[] { 1, 101, 1001 })
                Table(first);
        }

        [Test, Explicit("a measurement; run it by name")]
        public void WhoseTape()
        {
            foreach (int first in new[] { 1, 101, 1001 })
            {
                var owners = new List<string>();
                int sent = 0;
                for (int seed = first; seed < first + Seeds; seed++)
                {
                    var episode = EpisodeStage.New(seed);
                    EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
                    owners.Add(episode.Owner.Id);
                    sent += episode.TimesSent > 0 ? 1 : 0;
                }
                TestContext.WriteLine($"seeds {first} to {first + Seeds - 1}: " + string.Join(", ", owners.GroupBy(o => o).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")) + $"; sent {sent}");
            }
        }

        [Test, Explicit("a measurement; run it by name")]
        public void MeasureWithMoves()
        {
            foreach (int first in new[] { 1, 101, 1001 })
                Table(first, moves: true);
        }

        // Both moves, of any kind and on anyone, at any two times between the tape and the choice. The same for all three choices.
        static Episode WithMoves(int seed, Midday midday = Midday.Moves) => WithMoves(EpisodeStage.New(seed), seed, midday);

        static Episode WithMoves(Episode episode, int seed, Midday midday)
        {
            if (midday == Midday.Nothing)
                return episode;
            var rng = new System.Random(seed * 31 + 17);
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var sim = episode.Sim;
            float now = sim.Clock.GameMinutes, left = EpisodeData.Minutes(episode.Data.choice) - now - 1f;
            foreach (float at in new[] { now + (float)rng.NextDouble() * left, now + (float)rng.NextDouble() * left }.OrderBy(t => t))
            {
                EpisodeStage.Until(episode, () => sim.Clock.GameMinutes >= Mathf.Floor(at), "the next move");
                if (midday == Midday.Nudge)
                {
                    sim.Value();
                    return episode;
                }
                var cast = sim.Agents.ToList();
                if (midday == Midday.MovesOnOthers)
                    cast.Remove(episode.Owner);
                int a = rng.Next(cast.Count), b = (a + 1 + rng.Next(cast.Count - 1)) % cast.Count;
                var move = (ProducerMove)rng.Next(3);
                if (midday == Midday.MovesOnOwner && cast[a] != episode.Owner && (move == ProducerMove.PickStar || cast[b] != episode.Owner))
                    a = cast.IndexOf(episode.Owner); // told the rumour, given the star, or sat with whoever it was
                if (a == b)
                    b = (a + 1) % cast.Count;
                sim.Producer.Issue(move, cast[a], cast[b]);
            }
            return episode;
        }

        enum Midday { Nothing, Nudge, Moves, MovesOnOwner, MovesOnOthers }

        /// <summary>
        /// How much the moves change, against the same seed and choice without
        /// them. Any small thing sends the rest of a day another way, so the
        /// same is asked of one extra draw from the cast's random numbers.
        /// </summary>
        [Test, Explicit("a measurement; run it by name")]
        public void DoTheMovesMatter()
        {
            var plain = Outcomes(Midday.Nothing);
            foreach (var midday in new[] { Midday.Nothing, Midday.Nudge, Midday.Moves, Midday.MovesOnOwner, Midday.MovesOnOthers })
            {
                var other = midday == Midday.Nothing ? Outcomes(Midday.Nothing) : Outcomes(midday);
                int endings = 0, stands = 0;
                var each = new int[3];
                for (int i = 0; i < plain.Count; i++)
                {
                    if (plain[i].ending != other[i].ending) { endings++; each[i / Seeds]++; }
                    if (plain[i].stands != other[i].stands) stands++;
                }
                TestContext.WriteLine($"{midday}: another ending in {endings} of {plain.Count} (Air {each[0]}, Bury {each[1]}, Warn {each[2]}), someone stands differently in {stands}");
            }
        }

        static List<(EpisodeEnding ending, string stands)> Outcomes(Midday midday)
        {
            var all = new List<(EpisodeEnding, string)>();
            foreach (var choice in new[] { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn })
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    var episode = EpisodeStage.New(seed);
                    var memories = new List<(AgentSim who, Memory memory)>();
                    episode.Sim.Remembered += (who, memory) => { if (episode.Choice != EpisodeChoice.None) memories.Add((who, memory)); };
                    EpisodeStage.Play(WithMoves(episode, seed, midday), choice);
                    var owner = episode.Owner;
                    string stands = "";
                    foreach (var other in episode.Sim.Agents.Where(a => a != owner)) // the way the closing cards add it up
                    {
                        float stand = memories.Where(m => m.memory.Over == episode.Tape.Secret && ((m.who == owner && m.memory.Who == other.Id) || (m.who == other && m.memory.Who == owner.Id))).Sum(m => m.memory.Strength)
                            + episode.Records.Where(r => r.Kind == RecordKind.Trust && ((r.Who == owner && r.Other == other) || (r.Who == other && r.Other == owner))).Sum(r => r.Amount) * episode.Data.trustWeight;
                        stands += other.Id + (stand > 0.01f ? " for, " : stand < -0.01f ? " against, " : " neither, ");
                    }
                    all.Add((episode.Ending, stands));
                }
            return all;
        }

        static void Table(int first, bool moves = false)
        {
            var endings = new[] { EpisodeEnding.OutAndStoodBy, EpisodeEnding.OutAndAlone, EpisodeEnding.InAndFine, EpisodeEnding.InAndFellOut, EpisodeEnding.NoTape };
            var choices = new[] { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn };
            var runs = new List<Episode>();
            foreach (var choice in choices)
                for (int seed = first; seed < first + Seeds; seed++)
                    runs.Add(EpisodeStage.Play(moves ? WithMoves(seed) : EpisodeStage.New(seed), choice));
            string Share(IEnumerable<Episode> of, System.Func<Episode, bool> that) => $"{100f * of.Count(that) / of.Count():0}%";
            string Times(IEnumerable<float> of)
            {
                var sorted = of.OrderBy(m => m).ToList();
                return sorted.Count == 0 ? "none" : $"{EpisodeData.Time(sorted[sorted.Count / 2])} ({EpisodeData.Time(sorted[0])} to {EpisodeData.Time(sorted[sorted.Count - 1])})";
            }

            TestContext.WriteLine($"\nSeeds {first} to {first + Seeds - 1}, {runs.Count} episodes, all of them got to the end{(moves ? ", both moves used before the choice" : "")}");
            TestContext.WriteLine("| Ending | All | Air | Bury | Warn |\n|---|---|---|---|---|");
            foreach (var ending in endings)
                TestContext.WriteLine($"| {ending} | {Share(runs, r => r.Ending == ending)} | " +
                    string.Join(" | ", choices.Select(c => Share(runs.Where(r => r.Choice == c).DefaultIfEmpty(runs[0]), r => r.Ending == ending))) + " |");

            var once = runs.Take(Seeds).ToList(); // the day up to the choice is the same for all three
            TestContext.WriteLine($"first admission of a secret: {Times(once.Where(r => r.Records.Any(x => x.Kind == RecordKind.Admission)).Select(r => r.Records.First(x => x.Kind == RecordKind.Admission).Minutes))}");
            TestContext.WriteLine($"someone had to be sent: {once.Count(r => r.TimesSent > 0)}, the tape came from someone sent: {once.Count(r => r.TapeWasSent)}, most times sent: {once.Max(r => r.TimesSent)}");
            TestContext.WriteLine($"the first tape had got out by the choice: {once.Count(r => FirstWasOut(r))}");
            TestContext.WriteLine($"every tape was out, so one more was sent: {once.Count(r => r.SentAgain)}, and the choice was about a known secret: {once.Count(r => r.WasKnown)}");
            TestContext.WriteLine($"choice at: {Times(once.Where(r => r.Choice != EpisodeChoice.None).Select(r => r.ChoiceMinutes))}");
            TestContext.WriteLine($"knew at the choice: " + string.Join(", ", Enumerable.Range(0, 5).Select(n => $"{n}: {once.Count(r => KnewAtChoice(r) == n)}")));
            TestContext.WriteLine($"length: {runs.Min(r => r.Steps) * Episode.StepMinutes / 60f:0.00} to {runs.Max(r => r.Steps) * Episode.StepMinutes / 60f:0.00} real minutes at 1x, without the cards");
            TestContext.WriteLine("cards: " + string.Join(", ", runs.SelectMany(r => r.Records).GroupBy(r => r.Memory?.Kind.ToString() ?? r.Kind.ToString()).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count() / (float)runs.Count:0.00}")));
            if (moves)
                TestContext.WriteLine("moves: " + string.Join(", ", once.SelectMany(r => r.Records).Where(r => r.Kind == RecordKind.Move).GroupBy(r => $"{r.Deed.Move} {r.Deed.Outcome}").OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            TestContext.WriteLine("tapes: " + string.Join(", ", once.GroupBy(r => r.Owner?.Id).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            foreach (var answer in choices)
                TestContext.WriteLine($"{answer}, owners: " + string.Join(", ", runs.Where(r => r.Choice == answer).GroupBy(r => r.Owner.Id).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            var warned = runs.Where(r => r.Choice == EpisodeChoice.Warn).ToList();
            TestContext.WriteLine("warned: " + string.Join(", ", warned.GroupBy(r => r.WarnAnswer).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
        }

        static bool FirstWasOut(Episode episode)
        {
            var first = episode.Sim.Secrets.Admissions.FirstOrDefault(a => a.Secret != null)?.Secret;
            return first != null && first.Exposed && first.Tellings[Secrets.ExposureCount - 1].Minutes <= episode.ChoiceMinutes && first.Tellings.All(t => t.From != Secret.Tape || episode.WasKnown);
        }

        static int KnewAtChoice(Episode episode) => episode.Records.TakeWhile(r => r.Kind != RecordKind.Choice).Count(r => r.Kind == RecordKind.Telling);
    }
}
