using System.Linq;
using System.Reflection;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class BoothInterviewTests
    {
        // Feed the live recorder the same observation in each arm of the paired run.
        static WitnessBeat Hear(Simulation sim, string kind = "row", bool observed = true)
        {
            var clip = new FootageClip { who = sim.Agents[0].Id, other = sim.Agents[1].Id,
                kind = kind, minutes = sim.Clock.GameMinutes, line = "I thought we agreed." };
            typeof(WitnessLog).GetMethod("Record", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(sim.Witnesses, new object[] { clip, observed });
            return sim.Witnesses.Beats.Last();
        }

        static Simulation Ready(int seed = 1, string place = "studio")
        {
            var sim = SetStage.Quiet(place, seed);
            sim.Agents[0].Position = SetStage.At(sim, "confession_booth").UsePoint;
            return sim;
        }

        static ProducerNote Call(Simulation sim, BoothQuestion question, WitnessBeat beat = null) =>
            sim.Producer.CallToBooth(sim.Agents[0], question, beat);

        static ProducerNote Finish(Simulation sim)
        {
            SetStage.Run(sim, 14);
            var note = sim.Producer.Notes.Last();
            Assert.AreNotEqual(ProducerOutcome.Waiting, note.Outcome);
            Assert.IsEmpty(sim.Secrets.Admissions);
            Assert.IsFalse(sim.Secrets.All.Any(s => s.Admitted || s.Exposed));
            return note;
        }

        [Test]
        public void SameSeedsSameExchangeDifferentQuestion()
        {
            int[] answers = new int[3], dodges = new int[3], refusals = new int[3];
            int gains = 0;
            var questions = new[] { BoothQuestion.Press, BoothQuestion.Ask, BoothQuestion.Bluff };
            for (int seed = 1; seed <= 320; seed++)
            {
                bool pressed = false;
                for (int i = 0; i < questions.Length; i++)
                {
                    var sim = Ready(seed);
                    var beat = Hear(sim, "grumble");
                    var who = sim.Agents[0];
                    float trust = sim.Producer.TrustOf(who);
                    bool bluff = questions[i] == BoothQuestion.Bluff;
                    Assert.AreEqual(ProducerOutcome.Waiting, Call(sim, questions[i], bluff ? null : beat).Outcome);
                    var note = Finish(sim);
                    Assert.AreEqual(1, sim.Producer.MovesLeft);
                    Assert.AreEqual(trust - (bluff ? Producer.BluffCost : 0), sim.Producer.TrustOf(who), .08f);
                    Assert.AreEqual(1, new ProducerDesk(sim.Producer).Deeds.Count);
                    Assert.AreEqual(1, sim.Witnesses.Beats.Count);
                    if (bluff) StringAssert.DoesNotContain(beat.ObservedLine, note.Said);
                    if (note.Outcome == ProducerOutcome.Worked) answers[i]++;
                    else if (note.Outcome == ProducerOutcome.Dodged) dodges[i]++;
                    else
                    {
                        Assert.AreEqual(ProducerOutcome.Refused, note.Outcome);
                        Assert.IsTrue(who.Memories.All.Any(m => m.Kind == MemoryKind.ProducerRefused));
                        refusals[i]++;
                    }
                    if (i == 0) pressed = note.Outcome == ProducerOutcome.Worked;
                    if (bluff && pressed && note.Outcome != ProducerOutcome.Worked) gains++;
                    if (bluff && !pressed) Assert.AreNotEqual(ProducerOutcome.Worked, note.Outcome);
                }
            }
            for (int i = 0; i < questions.Length; i++)
            {
                TestContext.WriteLine($"{questions[i]} answered {answers[i]}, dodged {dodges[i]}, refused {refusals[i]}");
                Assert.Greater(answers[i], 0);
                Assert.Greater(dodges[i], 0);
                Assert.Greater(refusals[i], 0);
            }
            Assert.Greater(gains, 0);
            Assert.AreEqual(answers[0] - answers[2], gains);
        }

        [Test]
        public void OnlyHeardLocalExchangesWithThisPersonCanBeUsed()
        {
            var sim = Ready();
            var who = sim.Agents[0];
            var foreign = Hear(Ready());
            foreach (var bad in new[] { foreign, Hear(sim, "row", false), Hear(sim, "intro", false),
                Hear(sim, "whisper"), Hear(sim, "confide"), Hear(sim, "confide_told"), Hear(sim, "told"), Hear(sim, "confession"), null })
                Assert.AreEqual(ProducerOutcome.Unavailable, Call(sim, BoothQuestion.Press, bad).Outcome);
            Assert.IsEmpty(sim.Producer.EvidenceFor(who, BoothQuestion.Press));
            var real = Hear(sim);
            Assert.IsEmpty(sim.Producer.EvidenceFor(sim.Agents[2], BoothQuestion.Press));
            Assert.AreEqual(ProducerOutcome.Unavailable, Call(sim, BoothQuestion.Ask, real).Outcome);
            Assert.AreEqual(2, sim.Producer.MovesLeft);
            Assert.AreEqual(ProducerOutcome.Waiting, Call(sim, BoothQuestion.Press, real).Outcome);
            SetStage.Run(sim, 2);
            typeof(WitnessBeat).GetProperty("ObservedLine").SetValue(real, "");
            Assert.AreEqual(ProducerOutcome.Expired, Finish(sim).Outcome);
        }

        [TestCase("studio")]
        [TestCase("velvet")]
        [TestCase("arcade")]
        [TestCase("pool")]
        [TestCase("story_room")]
        public void ACallTakesTheBoothAndCanBeInterrupted(string place)
        {
            var sim = Ready(8, place);
            var who = sim.Agents[0];
            Assert.AreEqual(ProducerOutcome.Waiting, Call(sim, BoothQuestion.Bluff).Outcome);
            Assert.IsTrue(sim.Privacy.IsConfessing(who));
            Assert.AreEqual(ProducerOutcome.Unavailable, sim.Producer.CallToBooth(sim.Agents[1], BoothQuestion.Bluff).Outcome);
            SetStage.Run(sim, 2);
            Assert.AreEqual(1, sim.Secrets.InBooth.Count);
            float trust = sim.Producer.TrustOf(who);
            who.Execute(Decision.Idle);
            SetStage.Run(sim, 1);
            Assert.AreEqual(ProducerOutcome.Expired, sim.Producer.Notes.Last().Outcome);
            Assert.AreEqual(1, sim.Producer.MovesLeft);
            Assert.AreEqual(trust, sim.Producer.TrustOf(who));
            Assert.IsEmpty(sim.Secrets.InBooth);
            Assert.IsEmpty(sim.Secrets.Admissions);
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(6)]
        [TestCase(16)]
        public void ReloadDoesNotLoseOrRepeatTheAnswer(int after)
        {
            var live = Ready(32);
            Call(live, BoothQuestion.Press, Hear(live));
            SetStage.Run(live, after);
            var copy = SaveStage.Load(SaveStage.Save("studio", live)).Sim;
            copy.Brain = _ => Decision.Idle;
            if (after == 2 || after == 6)
            {
                var visit = copy.Secrets.InBooth.Single();
                var current = copy.Producer.CurrentLine(visit);
                Assert.AreEqual(live.Producer.CurrentLine(live.Secrets.InBooth.Single()), current);
                Assert.IsNotEmpty(current);
                Assert.AreEqual(after == 6, visit.Speaking);
                if (visit.Speaking) Assert.AreEqual(visit.Text, current);
                else Assert.IsEmpty(visit.Text);
            }
            var expected = Finish(live);
            var actual = Finish(copy);
            Assert.AreEqual(expected.Outcome, actual.Outcome);
            Assert.AreEqual(expected.Said, actual.Said);
            Assert.AreEqual(1, copy.Producer.MovesLeft);
            Assert.AreEqual(2, copy.Producer.Notes.Count);
            Assert.AreEqual(1, copy.Producer.EvidenceFor(copy.Agents[0], BoothQuestion.Press).Count());
        }

        [Test]
        public void NoBoothOrScheduledTapeLeavesMovesUntouched()
        {
            var office = new Simulation(1);
            Assert.AreEqual(ProducerOutcome.Unavailable, Call(office, BoothQuestion.Bluff).Outcome);
            var episode = EpisodeTests.Still(17);
            episode.SkipOpening();
            episode.Sim.Clock.SetTimeOfDay(10, 24);
            Assert.AreEqual(ProducerOutcome.Unavailable, Call(episode.Sim, BoothQuestion.Bluff).Outcome);
            Assert.AreEqual(2, episode.Sim.Producer.MovesLeft);
        }

        static Episode Reload(Episode episode) =>
            SaveStage.Load(SaveStage.Save(episode.Data.set, episode.Sim, episode)).Episode;

        [Test]
        public void AWhisperStaysOffTheCardsAfterTheOnePublicRevealAndReload()
        {
            var episode = EpisodeTests.Known(17);
            episode.Answer((int)EpisodeChoice.Air - 1);
            episode = Reload(Reload(episode));
            var sim = episode.Sim;
            var beats = sim.Witnesses.Beats;
            Assert.AreEqual(1, beats.Count(b => b.Kind == "reveal" && b.Who == episode.Owner.Id));
            Assert.IsTrue(beats.Any(b => b.Kind == "whisper"));
            foreach (var whisper in beats.Where(b => b.Kind == "whisper"))
            {
                Assert.IsFalse(whisper.Observed);
                Assert.IsNull(whisper.PublicAt);
            }
            foreach (var agent in sim.Agents)
                foreach (var question in new[] { BoothQuestion.Ask, BoothQuestion.Press })
                    foreach (var beat in sim.Producer.EvidenceFor(agent, question))
                    {
                        Assert.IsTrue(beat.Observed);
                        CollectionAssert.DoesNotContain(new[] { "whisper", "confession", "reveal", "told", "confide" }, beat.Kind);
                    }
        }

        [Test]
        public void TheRouteMustFitBeforeTheScheduledCallEvenAfterReload()
        {
            var episode = EpisodeTests.Still(32);
            episode.SkipOpening();
            episode = Reload(episode);
            var sim = episode.Sim;
            var booth = SetStage.At(sim, "confession_booth");
            var far = sim.Agents.OrderByDescending(a => (a.Position - booth.UsePoint).sqrMagnitude).First();
            var deadline = EpisodeData.Minutes(episode.Data.call.first);
            int leave = (int)(deadline - booth.InteractionDuration - 2);
            sim.Clock.SetTimeOfDay(leave / 60, leave % 60);
            Assert.AreEqual(ProducerOutcome.Unavailable, sim.Producer.CallToBooth(far, BoothQuestion.Bluff).Outcome);
            Assert.AreEqual(2, sim.Producer.MovesLeft);
            far.Position = booth.UsePoint;
            Assert.AreEqual(ProducerOutcome.Waiting, sim.Producer.CallToBooth(far, BoothQuestion.Bluff).Outcome);
            EpisodeStage.Until(episode, () => sim.Clock.GameMinutes >= deadline, "the scheduled call");
            Assert.IsTrue(sim.Secrets.InBooth.All(c => c.Question == BoothQuestion.None));
            Assert.AreEqual(1, episode.TimesSent);
            Assert.IsNull(episode.Tape);
            EpisodeTests.AtChoice(episode);
            Assert.IsTrue(episode.TapeWasSent);
            Assert.IsNotNull(episode.Tape.Secret);
        }

        [Test]
        public void SomeoneTalkingInTheDoorwayOrAlreadyWalkingInHasPriority()
        {
            var sim = Ready();
            var booth = SetStage.At(sim, "confession_booth");
            var other = sim.Agents[1];
            other.Position = booth.UsePoint;
            other.EnterTalking(sim.Agents[2]);
            Assert.AreEqual(ProducerOutcome.Unavailable, Call(sim, BoothQuestion.Bluff).Outcome);
            other.ExitTalking();
            other.Execute(Decision.GoTo(booth));
            Assert.AreEqual(ProducerOutcome.Unavailable, Call(sim, BoothQuestion.Bluff).Outcome);
            Assert.AreEqual(2, sim.Producer.MovesLeft);
        }

        [Test]
        public void ReloadDuringABluffChargesTrustExactlyOnce()
        {
            var sim = Ready(8);
            var before = sim.Producer.TrustOf(sim.Agents[0]);
            Call(sim, BoothQuestion.Bluff);
            SetStage.Run(sim, 6);
            var copy = SaveStage.Load(SaveStage.Save("studio", sim)).Sim;
            copy.Brain = _ => Decision.Idle;
            var result = Finish(copy);
            Assert.AreEqual(Finish(sim).Said, result.Said);
            Assert.AreEqual(before - Producer.BluffCost, copy.Producer.TrustOf(copy.Agents[0]), .1f);
            Assert.AreEqual(1, copy.Producer.MovesLeft);
            Assert.AreEqual(1, new ProducerDesk(copy.Producer).Deeds.Count);
            Assert.IsEmpty(copy.Witnesses.Beats);
        }

        [Test]
        public void PlantedRumourIsHeardNowAndOnlyRecordedOnce()
        {
            for (int seed = 1; seed < 50; seed++)
            {
                var episode = EpisodeTests.Still(seed);
                episode.SkipOpening();
                var sim = episode.Sim;
                var note = sim.Producer.Issue(ProducerMove.PlantRumour, sim.Agents[0], sim.Agents[1]);
                if (note.Outcome != ProducerOutcome.Worked) continue;
                var beat = sim.Producer.EvidenceFor(sim.Agents[0], BoothQuestion.Ask).Single();
                Assert.AreEqual(note.Said, beat.ObservedLine);
                Assert.AreEqual(ProducerOutcome.Waiting, Call(sim, BoothQuestion.Ask, beat).Outcome);
                Assert.AreEqual(ProducerOutcome.Limited, Call(sim, BoothQuestion.Bluff).Outcome);
                EpisodeStage.Play(episode, EpisodeChoice.Bury);
                Assert.IsNotNull(episode.Tape.Secret);
                Assert.AreEqual(beat.Id, episode.Footage.Single(c => c.kind == "rumour").beatId);
                Assert.AreEqual(1, sim.Witnesses.Beats.Count(b => b.Kind == "rumour"));
                return;
            }
            Assert.Fail("No successful rumour");
        }
    }
}
