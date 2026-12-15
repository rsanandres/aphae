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
        static Episode WithMoves(int seed)
        {
            var episode = EpisodeStage.New(seed);
            var rng = new System.Random(seed * 31 + 17);
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var sim = episode.Sim;
            float now = sim.Clock.GameMinutes, left = EpisodeData.Minutes(episode.Data.choice) - now - 1f;
            foreach (float at in new[] { now + (float)rng.NextDouble() * left, now + (float)rng.NextDouble() * left }.OrderBy(t => t))
            {
                EpisodeStage.Until(episode, () => sim.Clock.GameMinutes >= Mathf.Floor(at), "the next move");
                int a = rng.Next(sim.Agents.Count), b = (a + 1 + rng.Next(sim.Agents.Count - 1)) % sim.Agents.Count;
                sim.Producer.Issue((ProducerMove)rng.Next(3), sim.Agents[a], sim.Agents[b]);
            }
            return episode;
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
