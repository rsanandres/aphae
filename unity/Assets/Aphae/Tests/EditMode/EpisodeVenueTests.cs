using System;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class EpisodeVenueTests
    {
        static Episode Start(string place, int seed)
        {
            var episode = new Episode(EpisodeStage.Set(seed, place));
            SaveStage.Listen(episode);
            Assert.AreEqual(place, episode.Data.set);
            episode.SkipOpening();
            episode.Sim.Duet?.Request();
            return episode;
        }

        static void Grade(Episode episode)
        {
            episode.StartCut();
            foreach (var clip in episode.Cut.footage.Take(3)) episode.PickMoment(clip.id);
            episode.ShowCut();
            Assert.IsTrue(episode.Cut.IsFull);
            Assert.AreEqual(2, episode.Cut.grades.Count);
        }

        [Test]
        public void ContinueInTheSameRoom([ValueSource(typeof(SaveStage), nameof(SaveStage.Sets))] string place)
        {
            var whole = Start(place, 7);
            EpisodeStage.Until(whole, () => whole.Sim.Clock.Hours == 10, "10:00");
            Episode Reload(Episode e) => SaveStage.Load(SaveStage.Save(place, e.Sim, e)).Episode;
            var loaded = Reload(whole);
            foreach (var e in new[] { whole, loaded })
            {
                EpisodeStage.Play(e, EpisodeChoice.Warn);
                Assert.AreEqual(900, e.ChoiceMinutes);
                Grade(e);
            }
            StateOf.AreSame(whole, loaded, place);
            StateOf.AreSame(whole, Reload(loaded), place + " grades");
        }

        [Test, Explicit("Five places, fifty full episodes each")]
        public void VenueSoak()
        {
            var data = CutData.Load();
            foreach (var place in SaveStage.Sets)
            {
                int latest = 0, sent = 0, longest = 0, stuck = 0, late = 0, valid = 0, shots = 0;
                var seen = new HashSet<string>();
                for (int seed = 1; seed <= 50; seed++)
                {
                    var e = Start(place, seed);
                    var walking = new int[e.Sim.Agents.Count];
                    var stationary = new int[walking.Length];
                    var previous = e.Sim.Agents.Select(a => a.Position).ToArray();
                    int peak = 0, stalled = 0;
                    bool AtCard()
                    {
                        for (int i = 0; i < walking.Length; i++)
                        {
                            var who = e.Sim.Agents[i];
                            walking[i] = who.State == AgentState.Walking ? walking[i] + 1 : 0;
                            stationary[i] = walking[i] > 0 && who.Position == previous[i] ? stationary[i] + 1 : 0;
                            previous[i] = who.Position;
                            peak = Math.Max(peak, walking[i]);
                            stalled = Math.Max(stalled, stationary[i]);
                        }
                        return EpisodeStage.AtChoice(e) || EpisodeStage.AtWrap(e);
                    }
                    EpisodeStage.Until(e, AtCard, "choice");
                    if (!EpisodeStage.AtChoice(e) || e.Sim.Clock.TimeString != "15:00") late++;
                    if (e.Tape == null) continue;
                    latest = Math.Max(latest, (int)e.Tape.Minutes);
                    if (e.TapeWasSent) sent++;
                    e.Answer(seed % 3);
                    EpisodeStage.Until(e, AtCard, "wrap");
                    longest = Math.Max(peak, longest);
                    if (peak * Episode.StepMinutes >= 30 || stalled * Episode.StepMinutes >= 15) stuck++;
                    Grade(e);
                    if (e.Ending != EpisodeEnding.NoTape) valid++;
                    if (e.Cut.footage.Any(c => data.Of(c.kind).still)) shots++;
                    foreach (var c in e.Footage.Where(c => data.Of(c.kind).still)) seen.Add(c.kind);
                }
                Console.WriteLine($"{place} sent {sent}, latest {latest}, late {late}, valid {valid}, longest {longest * Episode.StepMinutes}, stuck {stuck}, stills {shots}: {string.Join(", ", seen)}");
                Assert.AreEqual(50, valid);
                Assert.AreEqual(0, late + stuck);
            }
        }
    }
}
