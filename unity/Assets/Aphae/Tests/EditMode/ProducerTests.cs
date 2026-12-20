using System.Collections.Generic;
using System.Linq;
using System.Text;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>
    /// Producer moves: three a cast can refuse or ruin, two a day, from their own random numbers.
    /// Each test is aimed at one rule, so deleting that rule fails it.
    /// </summary>
    public class ProducerTests
    {
        const float Frame = 1f / 60f;

        static AgentSim Who(Simulation sim, string id) => sim.Agents.Single(agent => agent.Id == id);

        static Simulation Quiet(int seed)
        {
            var sim = new Simulation(seed) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        /// <summary>Two neighbouring couches and the whole cast, so a seat move has somewhere to land.</summary>
        static Simulation Room(int seed)
        {
            var office = new Office();
            office.PlaceExisting(OfficeObject.CreateStation("left", "couch", "Left", new Vector2(80f, 80f), new Vector2(80f, 100f)));
            office.PlaceExisting(OfficeObject.CreateStation("right", "couch", "Right", new Vector2(140f, 80f), new Vector2(140f, 100f)));
            office.AddSeatNeighbour("left", "right");
            var sim = new Simulation(seed, office, spawnCast: false) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            foreach (var id in PersonalityProfile.CastIds)
                sim.AddAgent(PersonalityProfile.Load(id), new Vector2(40f + sim.Agents.Count * 28f, 150f));
            return sim;
        }

        static void SetTrust(Simulation sim, float trust)
        {
            foreach (var agent in sim.Agents)
                sim.Producer.SetTrust(agent, trust);
        }

        static bool Has(AgentSim agent, MemoryKind kind, string about)
        {
            foreach (var memory in agent.Memories.All)
            {
                if (memory.Kind == kind && (about == null || memory.Who == about))
                    return true;
            }
            return false;
        }

        static int CountKind(Simulation sim, MemoryKind kind)
        {
            int count = 0;
            foreach (var agent in sim.Agents)
                foreach (var memory in agent.Memories.All)
                    if (memory.Kind == kind)
                        count++;
            return count;
        }

        static string SecretState(Simulation sim)
        {
            var text = new StringBuilder();
            foreach (var secret in sim.Secrets.All)
                text.Append(secret.Id).Append('|').Append(secret.Exposed).Append('|').Append(secret.Admitted)
                    .Append('|').Append(secret.Tellings.Count).Append('|').Append(secret.About).Append(';');
            text.Append(sim.Secrets.InBooth.Count).Append(';').Append(sim.Secrets.Admissions.Count);
            return text.ToString();
        }

        static string RunState(Simulation sim)
        {
            var text = new StringBuilder();
            foreach (var agent in sim.Agents)
            {
                text.Append(agent.Id).Append(':').Append(agent.Position.x.ToString("0.00")).Append(',')
                    .Append(agent.Position.y.ToString("0.00")).Append(',').Append(agent.State).Append(',')
                    .Append(agent.Action).Append(';');
                foreach (var memory in agent.Memories.All)
                    text.Append(memory.Kind).Append(memory.Who);
                text.Append('|').Append(sim.Producer != null ? sim.Producer.TrustOf(agent).ToString("0.00") : "-").Append(';');
            }
            if (sim.Producer != null)
            {
                foreach (var note in sim.Producer.Notes)
                    text.Append(note.Outcome).Append(note.Text).Append(';');
            }
            foreach (var secret in sim.Secrets.All)
                text.Append(secret.Id).Append(secret.Exposed).Append(secret.Admitted).Append(secret.Tellings.Count);
            text.Append('#').Append(sim.Value().ToString("0.0000"));
            return text.ToString();
        }

        // --- Seats ---

        [Test]
        public void SeatRivalsWorksWhenBothSitAndCoolOnEachOther()
        {
            int found = 0;
            for (int seed = 1; seed <= 40 && found == 0; seed++)
            {
                var sim = Room(seed);
                SetTrust(sim, 100f);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                var note = sim.Producer.Issue(ProducerMove.SeatRivals, alice, bob);
                if (note.Text != "On their way to the seats.")
                    continue;
                found++;
                sim.Tick(Frame);
                Assert.AreEqual(0f, alice.Memories.FeelingAbout(bob.Id, sim.Clock.GameMinutes), "the cold is written when they sit, not when they are asked");
                Assert.IsFalse(Has(alice, MemoryKind.ProducerTension, bob.Id), "sat together was written on the next tick, before either one sat");
                StringAssert.DoesNotContain("Sat together", sim.Producer.Notes[sim.Producer.Notes.Count - 1].Text);
                Assert.AreEqual(ActionType.GoToObject, alice.Action);
                Assert.AreEqual(ActionType.GoToObject, bob.Action);
                Assert.AreNotEqual(alice.TargetObject.Id, bob.TargetObject.Id);
                Assert.IsNull(note.Memory, "nothing remembered yet, so no memory decided it");
                alice.Position = alice.TargetObject.UsePoint;
                bob.Position = bob.TargetObject.UsePoint;
                for (int i = 0; i < 30 && (alice.UsingObject == null || bob.UsingObject == null); i++)
                    sim.Tick(Frame);
                Assert.IsNotNull(alice.UsingObject, "Alice never sat");
                Assert.IsNotNull(bob.UsingObject, "Bob never sat");
                Assert.Less(alice.Memories.FeelingAbout(bob.Id, sim.Clock.GameMinutes), 0f);
                Assert.Less(bob.Memories.FeelingAbout(alice.Id, sim.Clock.GameMinutes), 0f);
                var done = sim.Producer.Notes[sim.Producer.Notes.Count - 1];
                Assert.AreEqual(ProducerOutcome.Worked, done.Outcome);
                StringAssert.Contains("Sat together", done.Text);
            }
            Assert.Greater(found, 0, "high trust never produced a seating that worked");
        }

        [Test]
        public void SeatRivalsIsRefusedByTheOneWhoWillNotSit()
        {
            int found = 0;
            for (int seed = 1; seed <= 50 && found < 3; seed++)
            {
                var sim = Room(seed);
                SetTrust(sim, 0f);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                var note = sim.Producer.Issue(ProducerMove.SeatRivals, alice, bob);
                if (note.Outcome != ProducerOutcome.Refused)
                    continue;
                found++;
                Assert.AreEqual(AgentState.Idle, alice.State);
                Assert.AreEqual(AgentState.Idle, bob.State);
                Assert.AreEqual(0f, alice.Memories.FeelingAbout(bob.Id, sim.Clock.GameMinutes));
                Assert.IsTrue(Has(note.Who, MemoryKind.ProducerRefused, ""));
                StringAssert.DoesNotContain("made up", note.Text.ToLowerInvariant());
                Assert.Greater(sim.Producer.TrustOf(alice), -0.1f);
            }
            Assert.Greater(found, 0, "low trust never produced a refusal");
        }

        [Test]
        public void SeatRivalsBackfiresWhenTheyMakeUpAndLikeTheProducerLess()
        {
            int found = 0;
            for (int seed = 1; seed <= 50 && found < 3; seed++)
            {
                var sim = Room(seed);
                SetTrust(sim, 40f);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                float beforeA = sim.Producer.TrustOf(alice);
                float beforeB = sim.Producer.TrustOf(bob);
                var note = sim.Producer.Issue(ProducerMove.SeatRivals, alice, bob);
                if (note.Outcome != ProducerOutcome.Backfired)
                    continue;
                found++;
                Assert.Greater(alice.Memories.FeelingAbout(bob.Id, sim.Clock.GameMinutes), 0f);
                Assert.Greater(bob.Memories.FeelingAbout(alice.Id, sim.Clock.GameMinutes), 0f);
                Assert.Less(sim.Producer.TrustOf(alice), beforeA);
                Assert.Less(sim.Producer.TrustOf(bob), beforeB);
                Assert.AreNotEqual(ActionType.GoToObject, alice.Action, "making up is not taking the rival seats");
                Assert.IsFalse(Has(alice, MemoryKind.ProducerTension, bob.Id));
            }
            Assert.Greater(found, 0, "a middling trust never produced a backfire");
        }

        [Test]
        public void TheyDoSitDownInTheStudioWhenTheMoveWorks()
        {
            var set = PlayableSetDefinition.Load("studio");
            Assert.Greater(set.seatPairs.Length, 0);
            ProducerNote note = null;
            Simulation sim = null;
            for (int seed = 1; seed <= 20 && (note == null || note.Text != "On their way to the seats."); seed++)
            {
                sim = PlayableSetBuilder.CreateSimulation(set, seed);
                sim.EarlySocialHook = false;
                sim.Brain = _ => Decision.Idle;
                SetTrust(sim, 100f);
                note = sim.Producer.Issue(ProducerMove.SeatRivals, Who(sim, "alice"), Who(sim, "bob"));
            }
            Assert.AreEqual("On their way to the seats.", note.Text);
            Assert.IsFalse(sim.Producer.Notes[sim.Producer.Notes.Count - 1].Text.Contains("Sat together"));
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            bool seated = false;
            for (int i = 0; i < 60 * 25 && !seated; i++)
            {
                sim.Tick(Frame);
                seated = alice.UsingObject != null && bob.UsingObject != null;
            }
            Assert.IsTrue(seated, "they never took the neighbouring seats");
            Assert.AreNotEqual(alice.UsingObject.Id, bob.UsingObject.Id);
            var done = sim.Producer.Notes[sim.Producer.Notes.Count - 1];
            Assert.AreEqual(ProducerOutcome.Worked, done.Outcome);
            StringAssert.Contains("Sat together", done.Text);
            Assert.Less(alice.Memories.FeelingAbout(bob.Id, sim.Clock.GameMinutes), 0f);
        }

        // --- Rumours ---

        [Test]
        public void ARumourWorksWhenTheListenerCoolsAndMayPassItOnce()
        {
            int worked = 0, passed = 0;
            for (int seed = 1; seed <= 80; seed++)
            {
                var quiet = Quiet(seed);
                SetTrust(quiet, 100f);
                var again = Quiet(seed);
                SetTrust(again, 100f);
                string secrets = SecretState(again);
                var note = again.Producer.Issue(ProducerMove.PlantRumour, Who(again, "alice"), Who(again, "bob"));
                if (note.Outcome != ProducerOutcome.Worked)
                    continue;
                worked++;
                Assert.Less(Who(again, "alice").Memories.FeelingAbout("bob", again.Clock.GameMinutes), 0f);
                Assert.AreEqual(secrets, SecretState(again));
                Assert.AreEqual(quiet.Value(), again.Value(), "a rumour drew from the sim's own random numbers");
                if (worked == 1)
                {
                    again.Clock.Advance(180f);
                    Assert.AreEqual(secrets, SecretState(again), "a rumour became a secret once they had sat with it");
                }
                int secondhand = CountKind(again, MemoryKind.ProducerPassed);
                Assert.LessOrEqual(secondhand, 1, "a rumour is passed on once");
                if (secondhand == 1)
                    passed++;
                StringAssert.DoesNotContain("haunt the hallway", note.Text);
                StringAssert.DoesNotContain("freckles", note.Text);
            }
            Assert.Greater(worked, 0);
            Assert.Greater(passed, 0, "a believed rumour never got passed on");
            Assert.Less(passed, worked, "a believed rumour was always passed on");
        }

        [Test]
        public void ARumourIsRefusedWhenTheListenerDoesNotBuyIt()
        {
            int found = 0;
            for (int seed = 1; seed <= 40 && found == 0; seed++)
            {
                var sim = Quiet(seed);
                SetTrust(sim, 0f);
                var note = sim.Producer.Issue(ProducerMove.PlantRumour, Who(sim, "alice"), Who(sim, "bob"));
                if (note.Outcome != ProducerOutcome.Refused)
                    continue;
                found++;
                Assert.AreEqual(0f, Who(sim, "alice").Memories.FeelingAbout("bob", sim.Clock.GameMinutes));
                Assert.IsFalse(Has(Who(sim, "alice"), MemoryKind.ProducerRumour, "bob"));
                Assert.IsTrue(Has(note.Who, MemoryKind.ProducerRefused, ""));
                Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerPassed));
            }
            Assert.Greater(found, 0);
        }

        [Test]
        public void ARumourBackfiresWhenTheyTraceItToTheProducer()
        {
            int found = 0;
            for (int seed = 1; seed <= 40 && found == 0; seed++)
            {
                var sim = Quiet(seed);
                SetTrust(sim, 30f);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                float beforeA = sim.Producer.TrustOf(alice);
                float beforeB = sim.Producer.TrustOf(bob);
                string secrets = SecretState(sim);
                var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, bob);
                if (note.Outcome != ProducerOutcome.Backfired)
                    continue;
                found++;
                Assert.Greater(alice.Memories.FeelingAbout(bob.Id, sim.Clock.GameMinutes), 0f);
                Assert.Greater(bob.Memories.FeelingAbout(alice.Id, sim.Clock.GameMinutes), 0f);
                Assert.Less(sim.Producer.TrustOf(alice), beforeA);
                Assert.Less(sim.Producer.TrustOf(bob), beforeB);
                Assert.IsFalse(Has(alice, MemoryKind.ProducerRumour, bob.Id), "a backfire is not believing the rumour");
                Assert.AreEqual(secrets, SecretState(sim));
                Assert.AreEqual(0, sim.Secrets.InBooth.Count);
            }
            Assert.Greater(found, 0);
        }

        // --- The star ---

        [Test]
        public void AStarWorksWhenTheOthersSeekThemOut()
        {
            int worked = 0, drawn = 0, unchanged = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                var plain = new Simulation(seed) { EarlySocialHook = false };
                var starred = new Simulation(seed) { EarlySocialHook = false };
                var bob = Who(starred, "bob");
                starred.Producer.SetTrust(bob, 100f);
                var note = starred.Producer.Issue(ProducerMove.PickStar, bob, null);
                if (note.Outcome != ProducerOutcome.Worked)
                    continue;
                worked++;
                Assert.IsTrue(Has(Who(starred, "alice"), MemoryKind.ProducerStar, "bob"));
                Assert.Greater(Who(starred, "alice").Memories.FeelingAbout("bob", starred.Clock.GameMinutes), SocialMemory.Threshold);
                Assert.AreEqual(plain.Value(), starred.Value(), $"seed {seed}: the star drew from the sim's random numbers");

                void Ready(AgentSim agent)
                {
                    agent.Needs.Set(NeedType.Social, 55f);
                    agent.Needs.Set(NeedType.Hunger, 100f);
                    agent.Needs.Set(NeedType.Energy, 100f);
                    agent.Needs.Set(NeedType.Productivity, 100f);
                }
                Ready(Who(plain, "alice"));
                Ready(Who(starred, "alice"));
                var plainMove = new HeuristicBrain(plain).Decide(Who(plain, "alice"));
                var starMove = new HeuristicBrain(starred).Decide(Who(starred, "alice"));
                bool changed = plainMove.Agent?.Id != starMove.Agent?.Id;
                if (!changed)
                {
                    Assert.IsNull(starMove.Memory, $"seed {seed}");
                    unchanged++;
                    continue;
                }
                Assert.AreEqual("bob", starMove.Agent.Id, $"seed {seed}");
                Assert.AreEqual(MemoryKind.ProducerStar, starMove.Memory.Kind, $"seed {seed}");
                StringAssert.Contains("had the star", starMove.Reason);
                drawn++;
            }
            Assert.Greater(worked, 0);
            Assert.Greater(drawn, 0, "the star never pulled anyone");
            Assert.Greater(unchanged, 0, "the star left nobody a choice");
        }

        [Test]
        public void AStarIsRefusedWhenTheyHandItBack()
        {
            int found = 0;
            for (int seed = 1; seed <= 40 && found == 0; seed++)
            {
                var sim = Quiet(seed);
                SetTrust(sim, 0f);
                var bob = Who(sim, "bob");
                float before = sim.Producer.TrustOf(bob);
                var note = sim.Producer.Issue(ProducerMove.PickStar, bob, null);
                if (note.Outcome != ProducerOutcome.Refused)
                    continue;
                found++;
                Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerStar));
                Assert.AreEqual(before, sim.Producer.TrustOf(bob));
                Assert.IsTrue(Has(bob, MemoryKind.ProducerRefused, ""));
                StringAssert.Contains("back", note.Text.ToLowerInvariant());
            }
            Assert.Greater(found, 0);
        }

        [Test]
        public void AStarBackfiresWhenTheOthersCloseRanksAndLeaveThemOut()
        {
            int found = 0;
            for (int seed = 1; seed <= 40 && found == 0; seed++)
            {
                var sim = Quiet(seed);
                SetTrust(sim, 20f);
                var bob = Who(sim, "bob");
                var alice = Who(sim, "alice");
                var clara = Who(sim, "clara");
                float before = sim.Producer.TrustOf(alice);
                var note = sim.Producer.Issue(ProducerMove.PickStar, bob, null);
                if (note.Outcome != ProducerOutcome.Backfired)
                    continue;
                found++;
                float now = sim.Clock.GameMinutes;
                Assert.Less(alice.Memories.FeelingAbout(bob.Id, now), -SocialMemory.Threshold);
                Assert.Greater(alice.Memories.FeelingAbout(clara.Id, now), 0f);
                Assert.Less(sim.Producer.TrustOf(alice), before);
                Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerStar));
                clara.Position = alice.Position + new Vector2(500f, 0f);
                alice.Needs.Set(NeedType.Social, 55f);
                var decision = new HeuristicBrain(sim).Decide(alice);
                Assert.AreNotEqual("bob", decision.Agent?.Id, "Alice still went to the star");
                StringAssert.Contains("star", decision.Reason);
            }
            Assert.Greater(found, 0);
        }

        // --- Limits, waiting, seeds ---

        [Test]
        public void TwoMovesADayAndTheThirdIsRefusedByTheLimit()
        {
            for (int seed = 1; seed <= 15; seed++)
            {
                var spent = Quiet(seed);
                var clean = Quiet(seed);
                var alice = Who(spent, "alice");
                var bob = Who(spent, "bob");
                var first = spent.Producer.Issue(ProducerMove.PlantRumour, alice, bob);
                var second = spent.Producer.Issue(ProducerMove.PickStar, bob, null);
                Assert.AreNotEqual(ProducerOutcome.Limited, first.Outcome);
                Assert.AreNotEqual(ProducerOutcome.Limited, second.Outcome);
                Assert.AreEqual(0, spent.Producer.MovesLeft);
                var third = spent.Producer.Issue(ProducerMove.PlantRumour, alice, Who(spent, "clara"));
                Assert.AreEqual(ProducerOutcome.Limited, third.Outcome);
                Assert.AreEqual("No moves left today.", third.Text);
                Assert.AreEqual(0, spent.Producer.MovesLeft);
                int rumours = CountKind(spent, MemoryKind.ProducerRumour);
                spent.Producer.Issue(ProducerMove.PlantRumour, alice, Who(spent, "clara"));
                spent.Producer.Issue(ProducerMove.PickStar, bob, null);
                Assert.AreEqual(rumours, CountKind(spent, MemoryKind.ProducerRumour), "a refused extra move still planted a rumour");
                int limited = 0;
                foreach (var extra in spent.Producer.Notes)
                    if (extra.Outcome == ProducerOutcome.Limited)
                        limited++;
                Assert.AreEqual(1, limited, "asking again with nothing left added another note");
                Assert.AreEqual(first.Text, spent.Producer.Notes[0].Text, "a later empty ask pushed a real outcome out");

                spent.Clock.Advance(960f);
                clean.Clock.Advance(960f);
                var afterLimit = spent.Producer.Issue(ProducerMove.PickStar, alice, null);
                var fresh = clean.Producer.Issue(ProducerMove.PickStar, Who(clean, "alice"), null);
                Assert.AreEqual(fresh.Outcome, afterLimit.Outcome, $"seed {seed}: refusing the extra move drew a random number");
                Assert.AreEqual(fresh.Text, afterLimit.Text, $"seed {seed}");
            }
        }

        [Test]
        public void AWaitingMoveExpiresWhenTheDayEndsAndIsNotGivenBack()
        {
            var sim = Quiet(3);
            var alice = Who(sim, "alice");
            alice.Needs.Set(NeedType.Hunger, 10f);
            var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, Who(sim, "bob"));
            Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome);
            Assert.AreEqual(1, sim.Producer.MovesLeft);
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour));

            sim.Clock.Advance(960f);
            Assert.AreEqual(2, sim.Clock.Day);
            Assert.AreEqual(2, sim.Producer.MovesLeft);
            var last = sim.Producer.Notes[sim.Producer.Notes.Count - 1];
            Assert.AreEqual(ProducerOutcome.Expired, last.Outcome);
            StringAssert.Contains("expired", last.Text);
            StringAssert.DoesNotContain("given back", last.Text);
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour));
            Assert.AreEqual(0f, alice.Memories.FeelingAbout("bob", sim.Clock.GameMinutes));
        }

        [Test]
        public void CancellingAWaitingMoveReturnsTheChargeTheSameDay()
        {
            var sim = Quiet(6);
            var alice = Who(sim, "alice");
            alice.Needs.Set(NeedType.Hunger, 10f);
            var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, Who(sim, "bob"));
            Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome);
            Assert.AreEqual(1, sim.Producer.MovesLeft);
            Assert.IsTrue(sim.Producer.Cancel());
            Assert.AreEqual(2, sim.Producer.MovesLeft, "cancel did not return the charge");
            Assert.AreEqual(0, sim.Producer.WaitingCount);
            alice.Needs.Set(NeedType.Hunger, 100f);
            sim.Tick(Frame);
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour), "the cancelled move still happened");
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRefused));
        }

        [Test]
        public void HungerTirednessAndAConfessionComeBeforeAMove()
        {
            void Waits(System.Action<Simulation, AgentSim> hold, string why)
            {
                var sim = Quiet(4);
                var alice = Who(sim, "alice");
                hold(sim, alice);
                var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, Who(sim, "bob"));
                Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome, why);
                Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour), why);
                Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerMadeUp), why);
            }

            Waits((_, alice) => alice.Needs.Set(NeedType.Hunger, 10f), "hunger");
            Waits((_, alice) => alice.Needs.Set(NeedType.Energy, 10f), "tiredness");

            var confessing = Quiet(4);
            var speaker = Who(confessing, "alice");
            var booth = confessing.Office.Place(OfficeObject.ConfessionBooth, new Vector2(140f, 48f));
            Assert.IsNotNull(booth);
            speaker.Position = booth.UsePoint;
            speaker.Execute(Decision.GoTo(booth).Because("Going to the booth"));
            for (int i = 0; i < 12 && confessing.Secrets.InBooth.Count == 0; i++)
                confessing.Tick(Frame);
            Assert.AreSame(booth, speaker.UsingObject, "Alice never reached the booth");
            string secrets = SecretState(confessing);
            var held = confessing.Producer.Issue(ProducerMove.PickStar, speaker, null);
            Assert.AreEqual(ProducerOutcome.Waiting, held.Outcome, "confession");
            Assert.AreEqual(secrets, SecretState(confessing), "waiting on a confession touched a secret");
            Assert.AreSame(booth, speaker.UsingObject, "the move pulled her out of the booth");
        }

        [Test]
        public void NoMovesLeavesTheSeedWhereARunWithoutTheProducerLeavesIt()
        {
            string Trace(bool producer)
            {
                var sim = new Simulation(11, withProducer: producer);
                var text = new StringBuilder();
                for (int i = 0; i < 60 * 40; i++)
                {
                    sim.Tick(Frame);
                    if (i % 200 == 0)
                    {
                        foreach (var agent in sim.Agents)
                            text.Append(agent.Id).Append(agent.Position.x.ToString("0.00")).Append(agent.Position.y.ToString("0.00")).Append(agent.State);
                        foreach (var secret in sim.Secrets.All)
                            text.Append(secret.Exposed).Append(secret.Admitted).Append(secret.Tellings.Count);
                    }
                }
                text.Append(sim.Value().ToString("0.0000"));
                return text.ToString();
            }

            string bare = Trace(false);
            Assert.Greater(bare.Length, 50);
            Assert.AreEqual(bare, Trace(true));
            Assert.AreEqual(bare, Trace(true));
        }

        [Test]
        public void TheSameMovesAtTheSameTimesReplay()
        {
            string Play(int seed)
            {
                var sim = Quiet(seed);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                for (int i = 0; i < 40; i++)
                    sim.Tick(Frame);
                sim.Producer.Issue(ProducerMove.PlantRumour, alice, bob);
                alice.Needs.Set(NeedType.Energy, 10f);
                sim.Producer.Issue(ProducerMove.PickStar, bob, null);
                for (int i = 0; i < 80; i++)
                    sim.Tick(Frame);
                alice.Needs.Set(NeedType.Energy, 100f);
                for (int i = 0; i < 200; i++)
                    sim.Tick(Frame);
                sim.Producer.Issue(ProducerMove.PlantRumour, Who(sim, "clara"), alice);
                return RunState(sim);
            }

            string once = Play(4);
            Assert.AreEqual(once, Play(4));
            Assert.AreNotEqual(once, Play(5));
        }

        // --- Words, trust, seats from data ---

        [Test]
        public void TheForecastNamesAMemoryOnlyWhenItChangesTheOdds()
        {
            var sim = Quiet(9);
            var dave = sim.AddAgent(PersonalityProfile.Load("dave"), new Vector2(30f, 40f));
            var alice = Who(sim, "alice");
            string plain = sim.Producer.Forecast(ProducerMove.PlantRumour, dave, alice);
            StringAssert.DoesNotContain("rumour", plain);
            StringAssert.DoesNotContain("%", plain);
            Assert.IsFalse(plain.Any(char.IsDigit), plain);

            dave.Memories.Add(new Memory(MemoryKind.ProducerRumour, "alice", -0.1f, sim.Clock.GameMinutes));
            string weak = sim.Producer.Forecast(ProducerMove.PlantRumour, dave, alice);
            StringAssert.DoesNotContain("remembers the rumour", weak);

            dave.Memories.Add(new Memory(MemoryKind.ProducerRumour, "alice", -4f, sim.Clock.GameMinutes));
            string strong = sim.Producer.Forecast(ProducerMove.PlantRumour, dave, alice);
            Assert.AreEqual("Mona will probably refuse. She still remembers the rumour.", strong);

            int changed = 0, same = 0;
            for (int seed = 1; seed <= 80; seed++)
            {
                ProducerNote Run(bool remembered)
                {
                    var one = Quiet(seed);
                    var listener = Who(one, "alice");
                    if (remembered)
                        listener.Memories.Add(new Memory(MemoryKind.ProducerRumour, "bob", -4f, one.Clock.GameMinutes));
                    return one.Producer.Issue(ProducerMove.PlantRumour, listener, Who(one, "bob"));
                }

                var without = Run(false);
                var with = Run(true);
                bool flipped = without.Outcome != with.Outcome;
                Assert.AreEqual(flipped, with.Memory != null, $"seed {seed}: {without.Outcome} -> {with.Outcome}, memory {(with.Memory == null ? "unnamed" : with.Memory.Kind.ToString())}");
                if (flipped)
                {
                    Assert.AreEqual(MemoryKind.ProducerRumour, with.Memory.Kind);
                    StringAssert.Contains("I still remember the rumour.", with.Text);
                    changed++;
                }
                else
                {
                    StringAssert.DoesNotContain("remembers the rumour", with.Text);
                    same++;
                }
            }
            Assert.Greater(changed, 0);
            Assert.Greater(same, 0);
        }

        [Test]
        public void AskingWhatTheyWouldDoDoesNotChangeWhatTheyDo()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var asked = Quiet(seed);
                var quiet = Quiet(seed);
                asked.Producer.Forecast(ProducerMove.PlantRumour, Who(asked, "alice"), Who(asked, "bob"));
                asked.Producer.Forecast(ProducerMove.PickStar, Who(asked, "clara"), null);
                var fromAsk = asked.Producer.Issue(ProducerMove.PlantRumour, Who(asked, "alice"), Who(asked, "bob"));
                var fromQuiet = quiet.Producer.Issue(ProducerMove.PlantRumour, Who(quiet, "alice"), Who(quiet, "bob"));
                Assert.AreEqual(fromQuiet.Outcome, fromAsk.Outcome, $"seed {seed}");
                Assert.AreEqual(fromQuiet.Text, fromAsk.Text, $"seed {seed}");
            }
        }

        [Test]
        public void LowTrustRefusesAndBackfiresMoreThanHighTrust()
        {
            int Bad(float trust)
            {
                int bad = 0;
                for (int seed = 1; seed <= 200; seed++)
                {
                    var sim = Quiet(seed);
                    SetTrust(sim, trust);
                    var note = sim.Producer.Issue(ProducerMove.PlantRumour, Who(sim, "alice"), Who(sim, "bob"));
                    if (note.Outcome == ProducerOutcome.Refused || note.Outcome == ProducerOutcome.Backfired)
                        bad++;
                }
                return bad;
            }

            int low = Bad(8f);
            int high = Bad(95f);
            Assert.Greater(low, high);
            Assert.Greater(high, 0, "high trust never went wrong");
            Assert.Less(low, 200, "low trust never went right");
        }

        [Test]
        public void TrustStartsFromTheDataAndClimbsBackSlowly()
        {
            var sim = Quiet(2);
            var dave = sim.AddAgent(PersonalityProfile.Load("dave"), new Vector2(20f, 20f));
            Assert.Less(sim.Producer.TrustOf(dave), sim.Producer.TrustOf(Who(sim, "alice")));
            Assert.Less(sim.Producer.TrustOf(dave), 50f);
            float baseline = sim.Producer.TrustOf(dave);
            sim.Producer.SetTrust(dave, baseline - 18f);
            sim.Clock.Advance(15f * 60f);
            Assert.Less(sim.Producer.TrustOf(dave), baseline - 10f, "eighteen points of trust came back inside fifteen game hours");
            sim.Clock.Advance(3f * 1440f - 15f * 60f);
            Assert.Greater(sim.Producer.TrustOf(dave), baseline - 1f, "eighteen points of trust were not back after about three days");
        }

        [Test]
        public void SeatRivalsIsUnavailableWhereNoSeatsNeighbour()
        {
            var office = Quiet(1);
            Assert.IsFalse(office.Producer.SeatRivalsAvailable);
            int before = office.Producer.MovesLeft;
            var note = office.Producer.Issue(ProducerMove.SeatRivals, Who(office, "alice"), Who(office, "bob"));
            Assert.AreEqual(ProducerOutcome.Unavailable, note.Outcome);
            Assert.AreEqual("No two seats sit next to each other here.", note.Text);
            Assert.AreEqual(before, office.Producer.MovesLeft);
            Assert.AreEqual(AgentState.Idle, Who(office, "alice").State);

            var room = Room(1);
            Assert.IsTrue(room.Producer.SeatRivalsAvailable);
            var studio = PlayableSetDefinition.Load("studio");
            Assert.AreEqual("lounge_left", studio.seatPairs[0].a);
            Assert.AreEqual("lounge_center", studio.seatPairs[0].b);
            var sim = PlayableSetBuilder.CreateSimulation(studio, 1);
            Assert.IsTrue(sim.Producer.SeatRivalsAvailable);
        }

        [Test]
        public void AtStartingTrustTheThreeOutcomesAllHappen()
        {
            var tally = new Dictionary<string, int>();
            void Add(string move, ProducerOutcome outcome)
            {
                string key = move + " " + outcome;
                tally[key] = tally.TryGetValue(key, out int n) ? n + 1 : 1;
            }

            for (int seed = 1; seed <= 300; seed++)
            {
                var seat = Room(seed);
                var people = seat.Agents;
                int i = (seed - 1) % people.Count;
                int j = seed % people.Count;
                var seatNote = seat.Producer.Issue(ProducerMove.SeatRivals, people[i], people[j]);
                var seatOutcome = seatNote.Text == "On their way to the seats." ? ProducerOutcome.Worked : seatNote.Outcome;
                Add("seat", seatOutcome);

                var rumour = Room(seed);
                var cast = rumour.Agents;
                Add("rumour", rumour.Producer.Issue(ProducerMove.PlantRumour, cast[i], cast[j]).Outcome);

                var star = Room(seed);
                Add("star", star.Producer.Issue(ProducerMove.PickStar, star.Agents[i], null).Outcome);
            }

            var report = new StringBuilder();
            foreach (var move in new[] { "seat", "rumour", "star" })
            {
                int worked = tally.TryGetValue(move + " Worked", out int w) ? w : 0;
                int refused = tally.TryGetValue(move + " Refused", out int r) ? r : 0;
                int backfired = tally.TryGetValue(move + " Backfired", out int b) ? b : 0;
                report.AppendLine($"{move}: worked {worked}, refused {refused}, backfired {backfired}");
                Assert.Greater(worked, 0, move);
                Assert.Greater(refused, 0, move);
                Assert.Greater(backfired, 0, move);
            }
            TestContext.WriteLine(report.ToString());
        }

        [Test]
        public void TrustAloneChangesRefusalsAndBackfiresApart()
        {
            int Count(float trust, ProducerOutcome outcome)
            {
                int n = 0;
                for (int seed = 1; seed <= 200; seed++)
                {
                    var sim = Quiet(seed);
                    SetTrust(sim, trust);
                    var note = sim.Producer.Issue(ProducerMove.PlantRumour, Who(sim, "alice"), Who(sim, "bob"));
                    if (note.Outcome == outcome)
                        n++;
                }
                return n;
            }

            int refusedLow = Count(0f, ProducerOutcome.Refused);
            int refusedHigh = Count(100f, ProducerOutcome.Refused);
            int backfiredLow = Count(0f, ProducerOutcome.Backfired);
            int backfiredHigh = Count(100f, ProducerOutcome.Backfired);
            Assert.Greater(refusedLow, refusedHigh, "trust did not change refusals on its own");
            Assert.GreaterOrEqual(backfiredLow - backfiredHigh, 30, $"backfires were {backfiredLow} against {backfiredHigh}");
        }

        [Test]
        public void NoTrustAndNoMemoryCanSayTheyWillProbablyRefuse()
        {
            var sim = Quiet(2);
            var alice = Who(sim, "alice");
            sim.Producer.SetTrust(alice, 0f);
            string low = sim.Producer.Forecast(ProducerMove.PlantRumour, alice, Who(sim, "bob"));
            StringAssert.Contains("will probably refuse", low);
            StringAssert.Contains("trust", low.ToLowerInvariant());

            var dave = sim.AddAgent(PersonalityProfile.Load("dave"), new Vector2(12f, 12f));
            string starting = sim.Producer.Forecast(ProducerMove.PlantRumour, dave, alice);
            StringAssert.DoesNotContain("will probably refuse", starting);
        }

        [Test]
        public void TwoMemoriesThatOnlyMatterTogetherAreNotBlamedOnTrust()
        {
            var sim = Quiet(4);
            var emma = sim.AddAgent(PersonalityProfile.Load("emma"), new Vector2(16f, 16f));
            float now = sim.Clock.GameMinutes;
            emma.Memories.Add(new Memory(MemoryKind.ProducerRumour, "alice", -4f, now));
            emma.Memories.Add(new Memory(MemoryKind.ProducerRumour, "bob", -4f, now + 1f));
            string forecast = sim.Producer.Forecast(ProducerMove.PlantRumour, emma, Who(sim, "alice"));
            StringAssert.Contains("more than one", forecast.ToLowerInvariant());
            StringAssert.DoesNotContain("does not trust", forecast);
            StringAssert.DoesNotContain("remembers the rumour", forecast);
        }

        [Test]
        public void TheSecondPersonsHungerOrTirednessHoldsTheMove()
        {
            void Second(NeedType need, string why)
            {
                var sim = Quiet(8);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                alice.Needs.Set(NeedType.Hunger, 100f);
                alice.Needs.Set(NeedType.Energy, 100f);
                bob.Needs.Set(NeedType.Hunger, 100f);
                bob.Needs.Set(NeedType.Energy, 100f);
                bob.Needs.Set(need, 40f);
                var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, bob);
                Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome, why);
                StringAssert.Contains("Hunger, tiredness", note.Text, why);
                Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour), why);
            }

            Second(NeedType.Hunger, "the second person's hunger");
            Second(NeedType.Energy, "the second person's tiredness");
        }

        [Test]
        public void SomeoneAlreadyEatingIsLeftAlone()
        {
            var sim = Quiet(9);
            var alice = Who(sim, "alice");
            alice.Needs.Set(NeedType.Hunger, 100f);
            alice.Needs.Set(NeedType.Energy, 100f);
            var coffee = sim.Office.Place("coffee_machine", new Vector2(40f, 40f));
            alice.Position = coffee.UsePoint;
            alice.Execute(Decision.GoTo(coffee).Because("Getting a coffee"));
            for (int i = 0; i < 20 && alice.UsingObject != coffee; i++)
                sim.Tick(Frame);
            Assert.AreSame(coffee, alice.UsingObject, "Alice never reached the coffee");
            alice.Needs.Set(NeedType.Hunger, 100f);
            alice.Needs.Set(NeedType.Energy, 100f);
            var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, Who(sim, "bob"));
            Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome, "eating did not hold the move");
            Assert.AreSame(coffee, alice.UsingObject, "the move pulled her off the coffee");
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour));
        }

        [Test]
        public void WalkingToTheBoothHoldsTheMove()
        {
            var sim = Quiet(10);
            var alice = Who(sim, "alice");
            alice.Needs.Set(NeedType.Hunger, 100f);
            alice.Needs.Set(NeedType.Energy, 100f);
            var booth = sim.Office.Place(OfficeObject.ConfessionBooth, new Vector2(200f, 40f));
            alice.Position = new Vector2(40f, 40f);
            alice.Execute(Decision.GoTo(booth).Because("Going to the booth"));
            Assert.AreEqual(AgentState.Walking, alice.State);
            Assert.IsNull(alice.UsingObject);
            var note = sim.Producer.Issue(ProducerMove.PickStar, alice, null);
            Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome, "walking to the booth did not hold the move");
            Assert.AreEqual(AgentState.Walking, alice.State, "the move stopped her on the way");
        }

        [Test]
        public void ATakenPairOfSeatsWaitsWithItsOwnExplanation()
        {
            var sim = Room(11);
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            foreach (var agent in sim.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            OfficeObject left = null, right = null;
            foreach (var obj in sim.Office.Objects)
            {
                if (obj.Id == "left") left = obj;
                if (obj.Id == "right") right = obj;
            }
            Assert.IsTrue(left.Occupy(alice));
            Assert.IsTrue(right.Occupy(bob));
            var note = sim.Producer.Issue(ProducerMove.SeatRivals, alice, bob);
            Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome);
            Assert.AreEqual("The neighbouring seats are taken.", note.Text);
            StringAssert.DoesNotContain("Hunger", note.Text);
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerTension));
        }

        [Test]
        public void AMoveThatWaitedIsCarriedOutOnceTheyAreFree()
        {
            var sim = Quiet(12);
            var alice = Who(sim, "alice");
            alice.Needs.Set(NeedType.Hunger, 10f);
            var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, Who(sim, "bob"));
            Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome);
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour));
            alice.Needs.Set(NeedType.Hunger, 100f);
            alice.Needs.Set(NeedType.Energy, 100f);
            sim.Tick(Frame);
            Assert.AreEqual(0, sim.Producer.WaitingCount, "the waiting move was never carried out");
            var done = sim.Producer.Notes[sim.Producer.Notes.Count - 1];
            Assert.AreNotEqual(ProducerOutcome.Waiting, done.Outcome);
            Assert.IsTrue(
                done.Outcome == ProducerOutcome.Worked ||
                done.Outcome == ProducerOutcome.Refused ||
                done.Outcome == ProducerOutcome.Backfired);
        }

        [Test]
        public void SeatRivalsUsesTheMoreReluctantOfTheTwo()
        {
            int namedBob = 0, decided = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var sim = Room(seed);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                sim.Producer.SetTrust(alice, 100f);
                sim.Producer.SetTrust(bob, 0f);
                string forecast = sim.Producer.Forecast(ProducerMove.SeatRivals, alice, bob);
                Assert.IsTrue(forecast.StartsWith(CastNames.Of(bob)), forecast);
                var note = sim.Producer.Issue(ProducerMove.SeatRivals, alice, bob);
                if (note.Text == "On their way to the seats." || note.Outcome == ProducerOutcome.Refused || note.Outcome == ProducerOutcome.Backfired)
                {
                    decided++;
                    if (note.Who == bob || (note.Text != null && note.Text.Contains(CastNames.Of(bob) + ":")))
                        namedBob++;
                }
            }
            Assert.Greater(decided, 0);
            Assert.Greater(namedBob, decided * 3 / 4, "the roll did not follow the more reluctant person");
        }

        [Test]
        public void APassedRumourIsNotAlwaysTheFirstPersonLeft()
        {
            int aliceHeard = 0, someoneElse = 0, passes = 0;
            for (int seed = 1; seed <= 120; seed++)
            {
                var sim = Quiet(seed);
                sim.AddAgent(PersonalityProfile.Load("dave"), new Vector2(80f, 40f));
                sim.AddAgent(PersonalityProfile.Load("emma"), new Vector2(100f, 40f));
                SetTrust(sim, 100f);
                var note = sim.Producer.Issue(ProducerMove.PlantRumour, Who(sim, "bob"), Who(sim, "clara"));
                if (note.Outcome != ProducerOutcome.Worked)
                    continue;
                AgentSim heard = null;
                foreach (var agent in sim.Agents)
                {
                    if (Has(agent, MemoryKind.ProducerPassed, "clara"))
                        heard = agent;
                }
                if (heard == null)
                    continue;
                passes++;
                if (heard.Id == "alice")
                    aliceHeard++;
                else
                    someoneElse++;
                string said = Who(sim, "bob").Reasons.Latest != null ? Who(sim, "bob").Reasons.Latest.Text : "";
                StringAssert.Contains(ProducerData.Load().Line("bob", "rumourPass"), said);
                StringAssert.Contains(ProducerData.Load().Line("bob", "rumourPass"), note.Text);
                StringAssert.DoesNotContain("I'm not saying I buy it", note.Text);
            }
            Assert.Greater(passes, 5, "not enough rumours were passed on to see who hears them");
            Assert.Greater(someoneElse, 0, "the first person in the cast always heard the rumour");
            Assert.Greater(aliceHeard, 0);
        }

        [Test]
        public void ARumourDoesNotBecomeASecretOnceNothingIsHidden()
        {
            int planted = 0;
            for (int seed = 1; seed <= 40 && planted == 0; seed++)
            {
                var sim = Quiet(seed);
                SetTrust(sim, 100f);
                var alice = Who(sim, "alice");
                var fileOf = typeof(Secrets).GetMethod("FileOf", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var file = fileOf.Invoke(sim.Secrets, new object[] { alice });
                file.GetType().GetField("Hidden").SetValue(file, null);
                var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, Who(sim, "bob"));
                if (note.Outcome != ProducerOutcome.Worked)
                    continue;
                planted++;
                Assert.IsTrue(Has(alice, MemoryKind.ProducerRumour, "bob"));
                sim.Clock.Advance(70f);
                var hidden = sim.Secrets.HiddenBy(alice);
                Assert.IsTrue(hidden == null || hidden.Source == null || hidden.Source.Kind != MemoryKind.ProducerRumour,
                    "a producer rumour became a secret: " + (hidden != null && hidden.Source != null ? hidden.Source.Kind.ToString() : "none"));
            }
            Assert.Greater(planted, 0, "a sure rumour never landed");
        }

        [Test]
        public void AMiddleChanceSaysTheyMayWellRefuse()
        {
            var sim = Quiet(2);
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            sim.Producer.SetTrust(alice, 20f);
            sim.Producer.SetTrust(bob, 100f);
            string forecast = sim.Producer.Forecast(ProducerMove.PlantRumour, alice, bob);
            StringAssert.Contains("may well refuse", forecast);
            StringAssert.DoesNotContain("is likely to refuse", forecast);
        }

        [Test]
        public void OnlyAPressingNeedHoldsAndTheWalkToFoodHoldsHigher()
        {
            ProducerNote Ask(Simulation sim, float hunger)
            {
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                foreach (var agent in sim.Agents)
                {
                    agent.Needs.Set(NeedType.Hunger, 100f);
                    agent.Needs.Set(NeedType.Energy, 100f);
                }
                alice.Needs.Set(NeedType.Hunger, hunger);
                return sim.Producer.Issue(ProducerMove.PlantRumour, alice, bob);
            }

            Assert.AreNotEqual(ProducerOutcome.Waiting, Ask(Quiet(21), 50f).Outcome, "a need of 50 is not yet first");
            Assert.AreEqual(ProducerOutcome.Waiting, Ask(Quiet(22), 40f).Outcome, "needFirst no longer holds at 40");

            var walking = Quiet(23);
            var alice = Who(walking, "alice");
            foreach (var agent in walking.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            alice.Needs.Set(NeedType.Hunger, 50f);
            var coffee = walking.Office.Place("coffee_machine", new Vector2(240f, 40f));
            alice.Position = new Vector2(40f, 40f);
            alice.Execute(Decision.GoTo(coffee).Because("Getting a coffee"));
            Assert.AreEqual(AgentState.Walking, alice.State);
            Assert.AreEqual(ProducerOutcome.Waiting, walking.Producer.Issue(ProducerMove.PlantRumour, alice, Who(walking, "bob")).Outcome,
                "walking to eat did not hold above needFirst");

            var later = Quiet(24);
            var full = Who(later, "alice");
            foreach (var agent in later.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            full.Needs.Set(NeedType.Hunger, 80f);
            var machine = later.Office.Place("coffee_machine", new Vector2(240f, 40f));
            full.Position = new Vector2(40f, 40f);
            full.Execute(Decision.GoTo(machine).Because("Getting a coffee"));
            Assert.AreEqual(AgentState.Walking, full.State);
            Assert.AreNotEqual(ProducerOutcome.Waiting, later.Producer.Issue(ProducerMove.PlantRumour, full, Who(later, "bob")).Outcome,
                "someone already on the way was held past the brain's own line");
        }

        [Test]
        public void TheSecondPersonsHungerStillHoldsAMoveThatIsAlreadyWaiting()
        {
            var sim = Quiet(25);
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            foreach (var agent in sim.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            alice.Needs.Set(NeedType.Hunger, 10f);
            var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, bob);
            Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome);
            alice.Needs.Set(NeedType.Hunger, 100f);
            bob.Needs.Set(NeedType.Hunger, 40f);
            sim.Tick(Frame);
            Assert.AreEqual(1, sim.Producer.WaitingCount, "the second person's hunger let a waiting move through");
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour));
            bob.Needs.Set(NeedType.Hunger, 100f);
            sim.Tick(Frame);
            Assert.AreEqual(0, sim.Producer.WaitingCount, "the move never went once both were free");
        }

        [Test]
        public void TwoSeatMovesAtOnceAreNotGivenTheSamePair()
        {
            int both = 0;
            for (int seed = 1; seed <= 80 && both < 20; seed++)
            {
                var sim = Pairs(seed, farPair: true, boothOverNear: false);
                SetTrust(sim, 100f);
                var first = sim.Producer.Issue(ProducerMove.SeatRivals, Who(sim, "alice"), Who(sim, "bob"));
                var second = sim.Producer.Issue(ProducerMove.SeatRivals, Who(sim, "clara"), Who(sim, "dave"));
                if (first.Text != "On their way to the seats." || second.Text != "On their way to the seats.")
                    continue;
                both++;
                string Pair(AgentSim person) => person.TargetObject != null ? person.TargetObject.Id : "";
                var one = new HashSet<string> { Pair(Who(sim, "alice")), Pair(Who(sim, "bob")) };
                var two = new HashSet<string> { Pair(Who(sim, "clara")), Pair(Who(sim, "dave")) };
                Assert.IsFalse(one.SetEquals(two), $"seed {seed}: both moves were sent to {string.Join(",", one)}");
                Assert.AreEqual(0, one.Count(id => two.Contains(id)), $"seed {seed}: the pairs share a seat");
            }
            Assert.Greater(both, 5, "two sure seat moves never both set off");
        }

        [Test]
        public void CancelWithdrawsOnlyTheLastOfTwoIdenticalRequests()
        {
            var sim = Quiet(6);
            var a = Who(sim, "alice");
            a.Needs.Set(NeedType.Hunger, 10f);
            var first = sim.Producer.Issue(ProducerMove.PickStar, a, null);
            var second = sim.Producer.Issue(ProducerMove.PickStar, a, null);
            Assert.IsTrue(sim.Producer.Cancel());
            Assert.IsTrue(second.CancelledWait);
            Assert.IsFalse(first.CancelledWait);
        }

        [Test]
        public void CancelWithdrawsBothTheOriginalWaitAndTheWalkToTheSeats()
        {
            for (int seed = 30; seed < 70; seed++)
            {
                var sim = Pairs(seed, farPair: false, boothOverNear: false);
                SetTrust(sim, 100f);
                var a = Who(sim, "alice");
                a.Needs.Set(NeedType.Hunger, 10f);
                var wait = sim.Producer.Issue(ProducerMove.SeatRivals, a, Who(sim, "bob"));
                a.Needs.Set(NeedType.Hunger, 100f);
                sim.Producer.Tick(0f);
                if (sim.Producer.WaitingCount == 0)
                    continue;
                Assert.AreEqual(2, sim.Producer.Notes.Count);
                Assert.IsTrue(sim.Producer.Cancel());
                Assert.IsTrue(wait.CancelledWait);
                Assert.IsTrue(sim.Producer.Notes[1].CancelledWait);
                return;
            }
            Assert.Fail("nobody set off for the seats");
        }

        [Test]
        public void EndingASeatMoveEarlyGivesTheSeatsBack()
        {
            Simulation Going(int seed, out AgentSim alice, out OfficeObject seat)
            {
                alice = null;
                seat = null;
                for (int n = seed; n < seed + 40; n++)
                {
                    var sim = Pairs(n, farPair: false, boothOverNear: false);
                    SetTrust(sim, 100f);
                    var note = sim.Producer.Issue(ProducerMove.SeatRivals, Who(sim, "alice"), Who(sim, "bob"));
                    if (note.Text != "On their way to the seats.")
                        continue;
                    alice = Who(sim, "alice");
                    seat = alice.TargetObject;
                    Assert.IsFalse(seat.IsAvailable, "the seat was not reserved when the move was accepted");
                    return sim;
                }
                Assert.Fail("a sure seat move never set off");
                return null;
            }

            var cancelled = Going(30, out var alice, out var seat);
            Assert.IsTrue(cancelled.Producer.Cancel());
            Assert.IsTrue(seat.IsAvailable, "cancel left the seat reserved");
            Assert.AreEqual(AgentState.Idle, alice.State, "cancel left them walking to the seat");
            var again = cancelled.Producer.Issue(ProducerMove.SeatRivals, alice, Who(cancelled, "bob"));
            Assert.AreNotEqual("The neighbouring seats are taken.", again.Text, "the freed seats could not be used again");

            var expired = Going(70, out var walker, out var reserved);
            expired.Clock.Advance(960f);
            Assert.IsTrue(reserved.IsAvailable, "a real expiry left the seat reserved");
            Assert.AreEqual(AgentState.Idle, walker.State);
            var last = expired.Producer.Notes[expired.Producer.Notes.Count - 1];
            Assert.AreEqual(ProducerOutcome.Expired, last.Outcome, "a real expiry was handed back");
        }

        [Test]
        public void AChatOnTheWayDoesNotLoseAnAgreedRivalsMove()
        {
            int agreed = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var office = new Office();
                office.PlaceExisting(OfficeObject.CreateStation("nearA", "couch", "Near A", new Vector2(96f, 64f), new Vector2(96f, 88f), 90f));
                office.PlaceExisting(OfficeObject.CreateStation("nearB", "couch", "Near B", new Vector2(160f, 64f), new Vector2(160f, 88f), 90f));
                office.AddSeatNeighbour("nearA", "nearB");
                var sim = new Simulation(seed, office, spawnCast: false) { EarlySocialHook = false };
                sim.Brain = _ => Decision.Idle;
                sim.AddAgent(PersonalityProfile.Load("alice"), new Vector2(48f, 140f));
                sim.AddAgent(PersonalityProfile.Load("bob"), new Vector2(220f, 140f));
                sim.AddAgent(PersonalityProfile.Load("clara"), new Vector2(270f, 48f));
                foreach (var agent in sim.Agents)
                {
                    agent.Needs.Set(NeedType.Hunger, 100f);
                    agent.Needs.Set(NeedType.Energy, 100f);
                }
                SetTrust(sim, 100f);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                var note = sim.Producer.Issue(ProducerMove.SeatRivals, alice, bob);
                if (note.Text != "On their way to the seats.")
                    continue;
                agreed++;
                Assert.AreEqual(AgentState.Walking, alice.State, $"seed {seed}: Alice was not on her way");
                Assert.AreEqual(AgentState.Walking, bob.State, $"seed {seed}: Bob was not on his way");
                var walker = seed % 2 == 0 ? alice : bob;
                var seat = walker.TargetObject;
                Assert.IsFalse(seat.IsAvailable, $"seed {seed}: the seat was not reserved");
                Assert.IsTrue(sim.Conversations.TryStart(Who(sim, "clara"), walker), $"seed {seed}: the chat never started");
                Assert.AreEqual(AgentState.Talking, walker.State, $"seed {seed}: the chat did not stop the walk");
                Assert.IsNull(walker.TargetObject, $"seed {seed}: they kept the walk into the chat");
                Assert.IsTrue(seat.IsOccupiedBy(walker), $"seed {seed}: the chat released the seat");

                bool midChat = false;
                float talked = 0f;
                while (sim.Conversations.IsBusy(walker) && talked < 40f)
                {
                    sim.Tick(0.5f);
                    talked += 0.5f;
                    if (!midChat && talked >= 5f)
                    {
                        midChat = true;
                        Assert.AreEqual(AgentState.Talking, walker.State, $"seed {seed}: they left the chat early");
                        Assert.IsTrue(seat.IsOccupiedBy(walker), $"seed {seed}: the seat was given up mid-chat");
                        Assert.AreEqual("On their way to the seats.", sim.Producer.Notes[sim.Producer.Notes.Count - 1].Text);
                    }
                }
                Assert.IsTrue(midChat, $"seed {seed}: the chat ended before it could be checked");
                Assert.IsFalse(sim.Conversations.IsBusy(walker), $"seed {seed}: the chat did not end");
                Assert.AreEqual(AgentState.Walking, walker.State, $"seed {seed}: the chat ended and they were not sent on");
                Assert.AreSame(seat, walker.TargetObject, $"seed {seed}: they were sent to a different seat");
                Assert.IsFalse(seat.IsAvailable, $"seed {seed}: the seat was free when they set off again");

                float waited = 0f;
                while (sim.Producer.WaitingCount > 0 && waited < 90f)
                {
                    sim.Tick(0.25f);
                    waited += 0.25f;
                }
                var last = sim.Producer.Notes[sim.Producer.Notes.Count - 1];
                Assert.AreEqual(ProducerOutcome.Worked, last.Outcome, $"seed {seed}: an agreed move was lost ({last.Text})");
                StringAssert.Contains("Sat together", last.Text);
                Assert.AreEqual(0, sim.Producer.WaitingCount, $"seed {seed}: still on their way");
            }
            Assert.Greater(agreed, 15, "too few agreed moves to show a chat does not lose them");
        }

        /// <summary>
        /// Studio couches are used for half a minute, and a chat is shorter than that,
        /// so one chat cannot show someone finishing the sit before the other arrives.
        /// Two chats can. The agreed move is sent again, not rolled again.
        /// </summary>
        [Test]
        public void OneWhoSatAndLeftBeforeTheOtherArrivesIsSentBackWithoutANewRoll()
        {
            float sit = StudioSitLength();
            Assert.Less(sit, 90f, "this is the old 90 second sit, which outlasts one chat");
            Simulation sim = null;
            AgentSim alice = null, bob = null, clara = null;
            OfficeObject aliceSeat = null, bobSeat = null;
            for (int seed = 1; seed <= 40 && alice == null; seed++)
            {
                var office = new Office();
                office.PlaceExisting(OfficeObject.CreateStation("nearA", "couch", "Near A", new Vector2(96f, 64f), new Vector2(96f, 88f), sit));
                office.PlaceExisting(OfficeObject.CreateStation("nearB", "couch", "Near B", new Vector2(160f, 64f), new Vector2(160f, 88f), sit));
                office.AddSeatNeighbour("nearA", "nearB");
                sim = new Simulation(seed, office, spawnCast: false) { EarlySocialHook = false };
                sim.Brain = _ => Decision.Idle;
                sim.AddAgent(PersonalityProfile.Load("alice"), new Vector2(48f, 140f));
                sim.AddAgent(PersonalityProfile.Load("bob"), new Vector2(260f, 140f));
                sim.AddAgent(PersonalityProfile.Load("clara"), new Vector2(270f, 48f));
                foreach (var agent in sim.Agents)
                {
                    agent.Needs.Set(NeedType.Hunger, 100f);
                    agent.Needs.Set(NeedType.Energy, 100f);
                }
                SetTrust(sim, 100f);
                var note = sim.Producer.Issue(ProducerMove.SeatRivals, Who(sim, "alice"), Who(sim, "bob"));
                if (note.Text != "On their way to the seats.")
                    continue;
                alice = Who(sim, "alice");
                bob = Who(sim, "bob");
                clara = Who(sim, "clara");
                aliceSeat = alice.TargetObject;
                bobSeat = bob.TargetObject;
            }
            Assert.IsNotNull(alice, "a sure seat move never set off");
            Assert.AreNotSame(aliceSeat, bobSeat);
            alice.Position = aliceSeat.UsePoint;
            Assert.IsTrue(sim.Conversations.TryStart(clara, bob), "the first chat never started");

            bool sat = false, second = false, left = false;
            for (float t = 0f; t < sit + 80f && !left; t += 0.25f)
            {
                sim.Tick(0.25f);
                if (alice.UsingObject == aliceSeat)
                    sat = true;
                if (!second && sat && !sim.Conversations.IsBusy(bob))
                {
                    Assert.AreSame(aliceSeat, alice.UsingObject, "one chat already outlasted the studio sit");
                    Assert.IsTrue(sim.Conversations.TryStart(clara, bob), "the second chat never started");
                    second = true;
                }
                if (second && sat && alice.UsingObject == null)
                    left = true;
            }
            Assert.IsTrue(sat, "they never sat");
            Assert.IsTrue(second, "the second chat never happened");
            Assert.IsTrue(left, "they were still sitting when the wait ended");
            Assert.IsTrue(aliceSeat.IsAvailable, "the seat they left stayed reserved");
            Assert.IsTrue(bobSeat.IsAvailable, "the seat the other never reached stayed reserved");
            Assert.AreEqual(1, sim.Producer.WaitingCount, "the agreed move was dropped instead of put back to waiting");
            Assert.IsTrue(sim.Producer.IsOnTheWayToSit(alice) && sim.Producer.IsOnTheWayToSit(bob), "the booth could call them before the same yes is sent again");
            Assert.AreEqual(AgentState.Talking, bob.State, "putting the move back pulled him out of the second chat");
            Assert.AreNotEqual(AgentState.Walking, alice.State, "she was sent back to the seat she had already left");

            bob.Needs.Set(NeedType.Hunger, 10f);
            alice.Needs.Set(NeedType.Hunger, 10f);
            for (float t = 0f; t < 40f && sim.Conversations.IsBusy(bob); t += 0.25f)
                sim.Tick(0.25f);
            Assert.IsFalse(sim.Conversations.IsBusy(bob), "the second chat did not end");
            Assert.AreNotEqual(AgentState.Walking, bob.State, "a later chat sent him back to the sofa");
            Assert.IsNull(bob.TargetObject, "a later chat still had him heading for the seat");
            Assert.AreNotEqual(AgentState.Walking, alice.State, "a later chat sent her back to the sofa");
            Assert.IsTrue(bobSeat.IsAvailable, "the second chat reserved the seat again");

            alice.Memories.Add(new Memory(MemoryKind.ProducerRefused, "", -80f, sim.Clock.GameMinutes));
            bob.Memories.Add(new Memory(MemoryKind.ProducerRefused, "", -80f, sim.Clock.GameMinutes));
            float trust = sim.Producer.TrustOf(alice);
            alice.Needs.Set(NeedType.Hunger, 100f);
            alice.Needs.Set(NeedType.Energy, 100f);
            bob.Needs.Set(NeedType.Hunger, 100f);
            bob.Needs.Set(NeedType.Energy, 100f);
            ProducerNote done = null;
            for (float t = 0f; t < sit + 20f; t += 0.25f)
            {
                sim.Tick(0.25f);
                var last = sim.Producer.Notes[sim.Producer.Notes.Count - 1];
                if (last.Outcome == ProducerOutcome.Refused || last.Outcome == ProducerOutcome.Backfired)
                {
                    done = last;
                    break;
                }
                if (last.Outcome == ProducerOutcome.Worked && last.Text.Contains("Sat together"))
                {
                    done = last;
                    break;
                }
            }
            Assert.IsNotNull(done, "the agreed move was never tried again");
            Assert.AreEqual(ProducerOutcome.Worked, done.Outcome, done.Text);
            StringAssert.Contains("Sat together", done.Text);
            Assert.AreEqual(trust, sim.Producer.TrustOf(alice), 0.01f, "the put-back was rolled again and backfired");
            Assert.AreEqual(1, sim.Producer.MovesLeft, "the put-back spent another move");
        }

        [Test]
        public void AHiddenResultDoesNotUseUpItsSeconds()
        {
            var strip = new ResultStrip();
            strip.Show(6f);
            strip.Advance(6f, visible: false);
            Assert.AreEqual(6f, strip.Left, 0.001f, "the six seconds elapsed while the strip was hidden");
            strip.Advance(6f, visible: true);
            Assert.LessOrEqual(strip.Left, 0f);
        }

        /// <summary>She stands up in the same step he sits down. Both have been seen, and the move must not stay stuck.</summary>
        [Test]
        public void OneWhoSitsAsTheOtherGetsUpIsNotLeftStuck()
        {
            const float sit = 30f;
            var office = new Office();
            office.PlaceExisting(OfficeObject.CreateStation("nearA", "couch", "Near A", new Vector2(96f, 64f), new Vector2(96f, 88f), sit));
            office.PlaceExisting(OfficeObject.CreateStation("nearB", "couch", "Near B", new Vector2(160f, 64f), new Vector2(160f, 88f), sit));
            office.AddSeatNeighbour("nearA", "nearB");
            var sim = new Simulation(3, office, spawnCast: false) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            sim.AddAgent(PersonalityProfile.Load("alice"), new Vector2(96f, 140f));
            sim.AddAgent(PersonalityProfile.Load("bob"), new Vector2(40f, 140f));
            foreach (var agent in sim.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            SetTrust(sim, 100f);
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            var note = sim.Producer.Issue(ProducerMove.SeatRivals, alice, bob);
            Assert.AreEqual("On their way to the seats.", note.Text);
            var aliceSeat = alice.TargetObject;
            var bobSeat = bob.TargetObject;
            Assert.AreNotSame(aliceSeat, bobSeat);
            alice.Position = aliceSeat.UsePoint;
            Vector2 hold = bob.Position;
            bool sitting = false;
            for (int i = 0; i < 800; i++)
            {
                if (sitting && alice.InteractDuration - alice.InteractTimer < 0.25f)
                    break;
                if (bob.State == AgentState.Walking)
                    bob.Position = hold;
                sim.Tick(0.05f);
                if (alice.UsingObject == aliceSeat)
                    sitting = true;
            }
            Assert.IsTrue(sitting, "she never sat");
            Assert.Greater(alice.InteractDuration - alice.InteractTimer, 0f, "she had already stood up");
            Assert.AreEqual(AgentState.Walking, bob.State, "he was not still on the way");
            Assert.IsNotNull(bob.Path, "he had no path to the seat");
            bob.Position = bob.Path[bob.Path.Count - 1];
            sim.Tick(0.25f);
            Assert.IsTrue(aliceSeat.IsAvailable && bobSeat.IsAvailable, "one sat down as the other got up, and the move stayed stuck");
            Assert.AreEqual(1, sim.Producer.WaitingCount, "the stuck move was dropped");
            alice.Position = new Vector2(48f, 140f);
            bob.Position = new Vector2(260f, 140f);
            alice.Memories.Add(new Memory(MemoryKind.ProducerRefused, "", -80f, sim.Clock.GameMinutes));
            bob.Memories.Add(new Memory(MemoryKind.ProducerRefused, "", -80f, sim.Clock.GameMinutes));
            float trust = sim.Producer.TrustOf(alice);
            ProducerNote done = null;
            for (float t = 0f; t < sit + 30f; t += 0.05f)
            {
                sim.Tick(0.05f);
                var last = sim.Producer.Notes[sim.Producer.Notes.Count - 1];
                if (last.Outcome == ProducerOutcome.Worked && last.Text.Contains("Sat together"))
                {
                    done = last;
                    break;
                }
                if (last.Outcome == ProducerOutcome.Refused || last.Outcome == ProducerOutcome.Backfired)
                {
                    done = last;
                    break;
                }
            }
            Assert.IsNotNull(done, "the move was left stuck");
            Assert.AreEqual(ProducerOutcome.Worked, done.Outcome, done.Text);
            Assert.AreEqual(trust, sim.Producer.TrustOf(alice), 0.01f, "the same-step put-back was rolled again");
        }

        [Test]
        public void PuttingASeatBackDoesNotStopSomeoneWhoIsNotHeadingForIt()
        {
            const float sit = 1f;
            var office = new Office();
            office.PlaceExisting(OfficeObject.CreateStation("nearA", "couch", "Near A", new Vector2(96f, 64f), new Vector2(96f, 88f), sit));
            office.PlaceExisting(OfficeObject.CreateStation("nearB", "couch", "Near B", new Vector2(160f, 64f), new Vector2(160f, 88f), sit));
            office.AddSeatNeighbour("nearA", "nearB");
            var coffee = OfficeObject.CreateStation("coffee", "coffee_machine", "Coffee", new Vector2(300f, 140f), new Vector2(300f, 160f));
            office.PlaceExisting(coffee);
            var sim = new Simulation(4, office, spawnCast: false) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            sim.AddAgent(PersonalityProfile.Load("alice"), new Vector2(96f, 140f));
            sim.AddAgent(PersonalityProfile.Load("bob"), new Vector2(260f, 140f));
            foreach (var agent in sim.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            SetTrust(sim, 100f);
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            var note = sim.Producer.Issue(ProducerMove.SeatRivals, alice, bob);
            Assert.AreEqual("On their way to the seats.", note.Text);
            var aliceSeat = alice.TargetObject;
            bob.Execute(Decision.GoTo(coffee).Because("Coffee"));
            Assert.AreSame(coffee, bob.TargetObject);
            alice.Position = aliceSeat.UsePoint;
            bool sat = false;
            for (int i = 0; i < 80; i++)
            {
                sim.Tick(0.25f);
                if (alice.UsingObject == aliceSeat)
                    sat = true;
                if (sat && alice.UsingObject == null)
                    break;
            }
            Assert.IsTrue(sat && alice.UsingObject == null, "she never left the seat");
            Assert.AreSame(coffee, bob.TargetObject, "the put-back halted someone who was not targeting the seat");
            Assert.AreNotEqual(AgentState.Idle, bob.State, "the put-back stood him up off the coffee");
        }

        /// <summary>What a Studio couch keeps someone for. The set leaves it at the couch's own length unless a station says otherwise.</summary>
        static float StudioSitLength()
        {
            float couch = OfficeObject.Create("couch", Vector2.zero).InteractionDuration;
            var set = PlayableSetDefinition.Load("studio");
            if (set == null || set.stations == null)
                return couch;
            foreach (var station in set.stations)
            {
                if (station.kind == "couch" && station.durationMinutes > 0f)
                    return station.durationMinutes;
            }
            return couch;
        }

        [Test]
        public void APairInsideAnActiveBoothIsNotGivenAndTheWaitDoesNotSpendTheCharge()
        {
            int sentOutside = 0;
            for (int seed = 1; seed <= 40 && sentOutside == 0; seed++)
            {
                var sim = Pairs(seed, farPair: true, boothOverNear: true);
                SendToBooth(sim);
                SetTrust(sim, 100f);
                var note = sim.Producer.Issue(ProducerMove.SeatRivals, Who(sim, "alice"), Who(sim, "bob"));
                if (note.Text != "On their way to the seats.")
                    continue;
                sentOutside++;
                string idA = Who(sim, "alice").TargetObject.Id;
                string idB = Who(sim, "bob").TargetObject.Id;
                Assert.IsFalse(idA == "nearA" || idA == "nearB" || idB == "nearA" || idB == "nearB",
                    "a pair inside the booth was handed to SendToSeat");
            }
            Assert.Greater(sentOutside, 0, "the free pair outside the booth was never used");

            var blocked = Pairs(41, farPair: false, boothOverNear: true);
            SendToBooth(blocked);
            SetTrust(blocked, 100f);
            var waiting = blocked.Producer.Issue(ProducerMove.SeatRivals, Who(blocked, "alice"), Who(blocked, "bob"));
            Assert.AreNotEqual("On their way to the seats.", waiting.Text);
            Assert.IsNull(Who(blocked, "alice").TargetObject, "the booth pair was still handed over");
            Assert.AreEqual(1, blocked.Producer.WaitingCount);
            blocked.Clock.Advance(960f);
            var last = blocked.Producer.Notes[blocked.Producer.Notes.Count - 1];
            Assert.AreEqual(ProducerOutcome.Returned, last.Outcome, "the booth wait expired and spent the charge");
            StringAssert.DoesNotContain("expired", last.Text.ToLowerInvariant());
            StringAssert.Contains("have it back", last.Text);

            var later = Pairs(42, farPair: false, boothOverNear: true);
            var clara = SendToBooth(later);
            SetTrust(later, 100f);
            later.Producer.Issue(ProducerMove.SeatRivals, Who(later, "alice"), Who(later, "bob"));
            Assert.AreEqual(1, later.Producer.WaitingCount);
            clara.Execute(Decision.Idle);
            later.Tick(Frame);
            var alice = Who(later, "alice");
            bool sent = alice.TargetObject != null && (alice.TargetObject.Id == "nearA" || alice.TargetObject.Id == "nearB");
            var latest = later.Producer.Notes[later.Producer.Notes.Count - 1];
            bool decided = sent || latest.Outcome == ProducerOutcome.Refused || latest.Outcome == ProducerOutcome.Backfired;
            Assert.IsTrue(decided, "the move was not tried again once the booth was free: " + latest.Text);
        }

        [Test]
        public void TwoPeopleJustSatAndAlreadyFedAreNotToldHungerComesFirst()
        {
            Simulation sim = null;
            AgentSim alice = null, bob = null;
            for (int seed = 1; seed <= 40 && alice == null; seed++)
            {
                sim = Pairs(seed, farPair: false, boothOverNear: false);
                SetTrust(sim, 100f);
                var note = sim.Producer.Issue(ProducerMove.SeatRivals, Who(sim, "alice"), Who(sim, "bob"));
                if (note.Text != "On their way to the seats.")
                    continue;
                alice = Who(sim, "alice");
                bob = Who(sim, "bob");
            }
            Assert.IsNotNull(alice, "a sure seat move never set off");
            alice.Position = alice.TargetObject.UsePoint;
            bob.Position = bob.TargetObject.UsePoint;
            for (int i = 0; i < 30 && (alice.UsingObject == null || bob.UsingObject == null); i++)
                sim.Tick(Frame);
            Assert.IsNotNull(alice.UsingObject);
            Assert.IsNotNull(bob.UsingObject);
            alice.Needs.Set(NeedType.Hunger, 100f);
            alice.Needs.Set(NeedType.Energy, 100f);
            bob.Needs.Set(NeedType.Hunger, 100f);
            bob.Needs.Set(NeedType.Energy, 100f);
            var next = sim.Producer.Issue(ProducerMove.PlantRumour, alice, bob);
            Assert.AreNotEqual(ProducerOutcome.Waiting, next.Outcome, next.Text);
            StringAssert.DoesNotContain("Hunger", next.Text);
        }

        [Test]
        public void AboutTwoFifthsOfRivalsAndRumoursWaitInTheStudio()
        {
            var set = PlayableSetDefinition.Load("studio");
            var rng = new System.Random(7);
            int rivals = 0, rumour = 0, star = 0;
            var waits = new List<int>();
            for (int i = 0; i < 200; i++)
            {
                int minutes = rng.Next(0, 601);
                var sim = PlayableSetBuilder.CreateSimulation(set, 1);
                for (int m = 0; m < minutes; m++)
                    sim.Tick(1f);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                bool rivalsHeld = sim.Producer.WouldWait(ProducerMove.SeatRivals, alice, bob);
                bool rumourHeld = sim.Producer.WouldWait(ProducerMove.PlantRumour, alice, bob);
                bool starHeld = sim.Producer.WouldWait(ProducerMove.PickStar, alice, null);
                if (rivalsHeld)
                    rivals++;
                if (rumourHeld)
                    rumour++;
                if (starHeld)
                    star++;
                if (!rivalsHeld && !rumourHeld)
                    continue;
                int wait = 0;
                while (wait < 240 && (rivalsHeld || rumourHeld))
                {
                    sim.Tick(1f);
                    wait++;
                    rivalsHeld = rivalsHeld && sim.Producer.WouldWait(ProducerMove.SeatRivals, alice, bob);
                    rumourHeld = rumourHeld && sim.Producer.WouldWait(ProducerMove.PlantRumour, alice, bob);
                }
                waits.Add(wait);
            }
            Assert.Greater(waits.Count, 0, "nothing was held, so there is no wait to measure");
            waits.Sort();
            int typical = waits[waits.Count / 2];
            int longer = waits[Mathf.Min(waits.Count - 1, (int)(waits.Count * 0.9f))];
            TestContext.WriteLine($"holds rivals {rivals}/200 rumour {rumour}/200 star {star}/200 typical {typical} longer {longer} waits {waits.Count}");

            Assert.Greater(rivals, 40, "rivals were almost never held");
            Assert.Less(rivals, 110, "rivals were held like the 70 percent line");
            Assert.Greater(rumour, 40, "rumours were almost never held");
            Assert.Less(rumour, 110, "rumours were held like the 70 percent line");
            Assert.Less(star, 80, "the star was held like the 70 percent line");
            Assert.Greater(typical, 5, "the waits were too short to be the measured ones");
            Assert.Less(typical, 40, "the typical wait was the long 70 percent one");
        }

        static OfficeObject Couch(string id, Vector2 at) =>
            OfficeObject.CreateStation(id, "couch", id, at, new Vector2(at.x, at.y + 20f));

        static Simulation Pairs(int seed, bool farPair, bool boothOverNear)
        {
            var office = new Office();
            office.PlaceExisting(Couch("nearA", new Vector2(80f, 80f)));
            office.PlaceExisting(Couch("nearB", new Vector2(140f, 80f)));
            office.AddSeatNeighbour("nearA", "nearB");
            if (farPair)
            {
                office.PlaceExisting(Couch("farA", new Vector2(420f, 80f)));
                office.PlaceExisting(Couch("farB", new Vector2(480f, 80f)));
                office.AddSeatNeighbour("farA", "farB");
            }
            if (boothOverNear)
            {
                var booth = OfficeObject.CreateStation("booth", OfficeObject.ConfessionBooth, "Booth", new Vector2(20f, 20f), new Vector2(20f, 36f));
                booth.PrivateArea = new PrivateArea(new Vector2(110f, 100f), new Vector2(0f, 1f), new Vector2(110f, 110f), 50f);
                office.PlaceExisting(booth);
            }
            var sim = new Simulation(seed, office, spawnCast: false) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            foreach (var id in PersonalityProfile.CastIds)
                sim.AddAgent(PersonalityProfile.Load(id), new Vector2(40f + sim.Agents.Count * 36f, 240f));
            foreach (var agent in sim.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            return sim;
        }

        static AgentSim SendToBooth(Simulation sim)
        {
            var clara = Who(sim, "clara");
            OfficeObject booth = null;
            foreach (var obj in sim.Office.Objects)
                if (obj.Type == OfficeObject.ConfessionBooth)
                    booth = obj;
            clara.Position = new Vector2(400f, 20f);
            clara.Execute(Decision.GoTo(booth).Because("Going to the booth"));
            Assert.AreEqual(AgentState.Walking, clara.State, "she never set off for the booth");
            Assert.IsNotNull(BoothPrivacy.BoothOf(clara));
            return clara;
        }
    }
}
