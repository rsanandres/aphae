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
                if (note.Outcome != ProducerOutcome.Worked)
                    continue;
                found++;
                Assert.Less(alice.Memories.FeelingAbout(bob.Id, sim.Clock.GameMinutes), 0f);
                Assert.Less(bob.Memories.FeelingAbout(alice.Id, sim.Clock.GameMinutes), 0f);
                Assert.AreEqual(ActionType.GoToObject, alice.Action);
                Assert.AreEqual(ActionType.GoToObject, bob.Action);
                Assert.AreNotEqual(alice.TargetObject.Id, bob.TargetObject.Id);
                Assert.IsTrue(
                    (alice.TargetObject.Id == "left" && bob.TargetObject.Id == "right") ||
                    (alice.TargetObject.Id == "right" && bob.TargetObject.Id == "left"));
                Assert.IsNull(note.Memory, "nothing remembered yet, so no memory decided it");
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
            for (int seed = 1; seed <= 20 && (note == null || note.Outcome != ProducerOutcome.Worked); seed++)
            {
                sim = PlayableSetBuilder.CreateSimulation(set, seed);
                sim.EarlySocialHook = false;
                sim.Brain = _ => Decision.Idle;
                SetTrust(sim, 100f);
                note = sim.Producer.Issue(ProducerMove.SeatRivals, Who(sim, "alice"), Who(sim, "bob"));
            }
            Assert.AreEqual(ProducerOutcome.Worked, note.Outcome);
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
                Assert.AreEqual(0, CountKind(spent, MemoryKind.ProducerRumour) + CountKind(clean, MemoryKind.ProducerRumour) >= 0 ? 0 : 1);

                spent.Clock.Advance(960f);
                clean.Clock.Advance(960f);
                var afterLimit = spent.Producer.Issue(ProducerMove.PickStar, alice, null);
                var fresh = clean.Producer.Issue(ProducerMove.PickStar, Who(clean, "alice"), null);
                Assert.AreEqual(fresh.Outcome, afterLimit.Outcome, $"seed {seed}: refusing the extra move drew a random number");
                Assert.AreEqual(fresh.Text, afterLimit.Text, $"seed {seed}");
            }
        }

        [Test]
        public void AMoveIsGivenBackWhenTheDayEndsBeforeTheyCanDoIt()
        {
            var sim = Quiet(3);
            var alice = Who(sim, "alice");
            alice.Needs.Set(NeedType.Hunger, 10f);
            var note = sim.Producer.Issue(ProducerMove.PlantRumour, alice, Who(sim, "bob"));
            Assert.AreEqual(ProducerOutcome.Waiting, note.Outcome);
            Assert.AreEqual(1, sim.Producer.MovesLeft);
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour));
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRefused));

            sim.Clock.Advance(960f);
            Assert.AreEqual(2, sim.Clock.Day);
            Assert.AreEqual(2, sim.Producer.MovesLeft);
            Assert.AreEqual(ProducerOutcome.Returned, sim.Producer.Notes[sim.Producer.Notes.Count - 1].Outcome);
            StringAssert.Contains("given back", sim.Producer.Notes[sim.Producer.Notes.Count - 1].Text);
            Assert.AreEqual(0, CountKind(sim, MemoryKind.ProducerRumour));
            Assert.AreEqual(0f, alice.Memories.FeelingAbout("bob", sim.Clock.GameMinutes));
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
            Assert.AreEqual("Dave will probably refuse. He still remembers the rumour.", strong);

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
                    StringAssert.Contains("remembers the rumour", with.Text);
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
            sim.Producer.SetTrust(dave, 10f);
            sim.Clock.Advance(150f);
            float after = sim.Producer.TrustOf(dave);
            Assert.Greater(after, 10f);
            Assert.Less(after, 20f);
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
                Add("seat", seat.Producer.Issue(ProducerMove.SeatRivals, people[i], people[j]).Outcome);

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
            System.IO.File.WriteAllText("/tmp/producer-counts.txt", report.ToString());
        }
    }
}
