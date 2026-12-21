using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class VelvetDuetTests
    {
        static Simulation Open()
        {
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("velvet"), 7);
            Quiet(sim);
            return sim;
        }

        static void Quiet(Simulation sim)
        {
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
        }

        static void Advance(Simulation sim, int seconds)
        {
            for (int i = 0; i < seconds * 60; i++) sim.Tick(1f / 60);
        }

        static byte[] Save(Simulation sim) =>
            SavedGame.Write("velvet", sim.Seed, new[] { new SavedGame.PlayedPlace("velvet", sim) });

        static Simulation Reload(Simulation sim)
        {
            var loaded = SavedGame.Read(Save(sim));
            Assert.IsEmpty(loaded.StartFresh);
            Quiet(loaded.Sim);
            return loaded.Sim;
        }

        [Test]
        public void OldVelvetSaveKeepsTheSoloAndAcceptsTheNewStation()
        {
            var old = PlayableSetDefinition.Load("velvet");
            old.stations = old.stations.Where(s => s.id != "harmony").ToArray();
            var sim = PlayableSetBuilder.CreateSimulation(old, 7);
            Quiet(sim);
            SetStage.Use(sim, sim.Agents[2], "microphone");
            Advance(sim, 4);
            var loaded = Reload(sim);
            Assert.AreEqual("microphone", loaded.Agents[2].UsingObject?.Id);
            Assert.AreEqual(sim.Agents[2].InteractTimer, loaded.Agents[2].InteractTimer);
            Assert.IsTrue(loaded.Duet.CanAsk);
        }

        [Test]
        public void RequestsInFreePlayWithTheNormalBrainCanBeHeardAndDeclined()
        {
            var sim = SetStage.Open("velvet", 7);
            for (int i = 0; i < 1440 && (sim.Duet.Completed == 0 || sim.Duet.Refused == 0); i++)
            {
                if (sim.Duet.CanAsk) sim.Duet.Request();
                Advance(sim, 1);
            }
            Assert.Positive(sim.Duet.Completed);
            Assert.Positive(sim.Duet.Refused);
        }

        [Test]
        public void RealWalksSharedChorusAndApplauseSurviveReload()
        {
            var sim = Open();
            sim.Agents[1].Relationships.With(sim.Agents[4].Name).Affinity = -12;
            sim.Duet.Request();
            sim = Reload(sim);
            for (int i = 0; i < 20 && !sim.Duet.Singing; i++) Advance(sim, 1);
            Assert.IsTrue(sim.Duet.Singing);
            Assert.AreEqual("microphone", sim.Agents[4].UsingObject.Id);
            Assert.AreEqual("harmony", sim.Agents[2].UsingObject.Id);
            Advance(sim, 9);
            var copy = Reload(sim);
            foreach (var room in new[] { sim, copy })
            {
                Assert.AreEqual(VelvetReaction.Heckle, room.Duet.Reaction(room.Agents[1]));
                Assert.IsTrue(room.Agents.Any(a => room.Duet.Reaction(a) == VelvetReaction.Clap));
                Advance(room, 10);
                Assert.AreEqual(1, room.Duet.Completed);
                Assert.IsTrue(room.Office.Objects.Single(o => o.Id == "harmony").IsAvailable);
                Assert.AreEqual("microphone", room.Agents[4].UsingObject.Id);
                Assert.IsTrue(room.Agents.All(a => room.Duet.Reaction(a) == VelvetReaction.None));
            }
        }

        // Alter the in-memory fields before writing so the damaged state still
        // has a valid file checksum and reaches the reader's consistency checks.
        static FieldInfo Field(string name) =>
            typeof(VelvetDuet).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);

        static void Set(Simulation sim, string name, object value) => Field(name).SetValue(sim.Duet, value);

        static Dictionary<AgentSim, VelvetReaction> Audience(Simulation sim) =>
            (Dictionary<AgentSim, VelvetReaction>)Field("_audience").GetValue(sim.Duet);

        static void Reject(Simulation sim)
        {
            var bytes = Save(sim);
            var error = Assert.Throws<SaveException>(() => SavedGame.Read(bytes));
            Assert.AreEqual(SaveProblem.Damaged, error.Problem);
        }

        static Simulation Chorus()
        {
            var sim = Open();
            sim.Duet.Request();
            for (int i = 0; i < 20 * 60 && !sim.Duet.Singing; i++) sim.Tick(SetStage.Frame);
            Assert.IsTrue(sim.Duet.Singing);
            return sim;
        }

        [TestCase("_wait", 60.01f)]
        [TestCase("_rest", 6.01f)]
        [TestCase("_beat", 14f)]
        public void BadTimersAreRejected(string field, float pastEnd)
        {
            var sim = field == "_beat" ? Chorus() : Open();
            foreach (float value in new[] { -0.01f, float.NegativeInfinity, float.PositiveInfinity, float.NaN, pastEnd })
            {
                Set(sim, field, value);
                Reject(sim);
            }
        }

        [Test]
        public void ContradictoryPhasesAndCountersAreRejected()
        {
            var sim = Open();
            Set(sim, "_beat", 1f);
            Reject(sim);
            Set(sim, "_beat", 0f);
            Set(sim, "_rest", 5f); // Longer than an ordinary intermission.
            Reject(sim);
            Set(sim, "_rest", 3f);
            Set(sim, "_wait", 1f);
            Reject(sim);

            sim = Chorus();
            foreach (string field in new[] { "_wait", "_rest" })
            {
                Set(sim, field, 1f);
                Reject(sim);
                Set(sim, field, 0f);
            }
            Set(sim, "_declined", sim.Agents[0]);
            Reject(sim);
            Set(sim, "_declined", null);
            foreach (string counter in new[] { "Completed", "Refused" })
            {
                var property = typeof(VelvetDuet).GetProperty(counter);
                property.SetValue(sim.Duet, -1);
                Reject(sim);
                property.SetValue(sim.Duet, 0);
            }
        }

        [Test]
        public void BrokenPairsAndPrematureBeatsAreRejected()
        {
            var sim = Open();
            sim.Duet.Request();
            sim.Tick(SetStage.Frame);
            Assert.IsFalse(sim.Duet.Singing);
            Set(sim, "_beat", 1f);
            Reject(sim);
            Set(sim, "_beat", 0f);
            Set(sim, "_lead", null);
            Set(sim, "_guest", null);
            Reject(sim);
            sim = Chorus();
            Set(sim, "_guest", null);
            Reject(sim);
            Set(sim, "_guest", sim.Agents[4]);
            Reject(sim);
            Set(sim, "_guest", sim.Agents[0]);
            Reject(sim);
            Set(sim, "_guest", sim.Agents[2]);
            Set(sim, "_lead", null);
            Reject(sim);
        }

        [Test]
        public void OnlyListenersCanClapOrHeckleAndOnlyDuringApplause()
        {
            var sim = Open();
            Audience(sim).Add(sim.Agents[0], VelvetReaction.Clap);
            Reject(sim);
            sim = Chorus();
            Set(sim, "_beat", 7.999f);
            Audience(sim).Add(sim.Agents[0], VelvetReaction.Heckle);
            Reject(sim);
            Set(sim, "_beat", 8f);
            foreach (var reaction in new[] { VelvetReaction.None, VelvetReaction.Refuse })
            {
                Audience(sim)[sim.Agents[0]] = reaction;
                Reject(sim);
            }
            foreach (int singer in new[] { 2, 4 })
            {
                Audience(sim).Clear();
                Audience(sim).Add(sim.Agents[singer], VelvetReaction.Clap);
                Reject(sim);
            }
        }

        [Test]
        public void DeclineNeedsARefusalAndAPositiveRestAndNeverLocksTheBrain()
        {
            var sim = Open();
            Set(sim, "_declined", sim.Agents[2]);
            Set(sim, "_rest", 6f);
            Reject(sim);
            sim = Open();
            sim.Agents[2].Needs.Set(NeedType.Energy, 5);
            sim.Duet.Request();
            sim.Tick(SetStage.Frame);
            Assert.AreEqual(1, sim.Duet.Refused);
            Assert.AreEqual(0, sim.Duet.Beat);
            sim = SavedGame.Read(Save(sim)).Sim;
            var tired = sim.Agents[2];
            Assert.AreEqual(VelvetReaction.Refuse, sim.Duet.Reaction(tired));
            Assert.AreEqual("couch", sim.Brain(tired).Object?.Type);
            Set(sim, "_rest", 0f);
            Reject(sim);
            Set(sim, "_rest", .001f);
            sim = Reload(sim);
            sim.Tick(SetStage.Frame);
            sim = Reload(sim);
            Assert.IsTrue(sim.Duet.CanAsk);
            Assert.AreEqual(VelvetReaction.None, sim.Duet.Reaction(sim.Agents[2]));
        }

        [Test]
        public void WalkingApplauseAndIntermissionBoundariesResumeExactlyOnce()
        {
            var sim = Open();
            sim.Duet.Request();
            sim.Tick(SetStage.Frame);
            sim = Reload(sim);
            Assert.AreEqual("Taking the stage", sim.Duet.Status);
            for (int i = 0; i < 20 * 60 && !sim.Duet.Singing; i++) sim.Tick(SetStage.Frame);
            Assert.IsTrue(sim.Duet.Singing);
            Set(sim, "_beat", 7.5f);
            sim = Reload(sim);
            sim.Tick(.5f);
            Assert.AreEqual(8, sim.Duet.Beat);
            sim = Reload(sim);
            Assert.AreEqual(3, Audience(sim).Count);
            Set(sim, "_beat", 13.999f);
            sim = Reload(sim);
            sim.Tick(SetStage.Frame);
            sim = Reload(sim);
            Assert.AreEqual(1, sim.Duet.Completed);
            Assert.AreEqual("Intermission", sim.Duet.Status);
            Assert.IsEmpty(Audience(sim));
            Assert.IsTrue(SetStage.At(sim, "harmony").IsAvailable);
            Advance(sim, 5);
            sim = Reload(sim);
            Assert.IsTrue(sim.Duet.CanAsk);
            Assert.AreEqual(1, sim.Duet.Completed);
        }

        [Test]
        public void AnExpiredRequestDoesNotLeaveANegativeTimer()
        {
            var sim = Open();
            foreach (var who in sim.Agents) who.Execute(Decision.Wander);
            Set(sim, "_wait", .001f);
            sim = Reload(sim);
            sim.Tick(SetStage.Frame);
            Assert.IsTrue(Reload(sim).Duet.CanAsk);
        }

        [Test]
        public void AnIdleRivalWhoAgreedToSitIsNotRecruited()
        {
            var sim = Open();
            AgentSim peel = sim.Agents[4], boo = sim.Agents[0];
            sim.Producer.SetTrust(peel, 100);
            sim.Producer.SetTrust(boo, 100);
            for (int i = 0; i < 3 && !sim.Producer.IsOnTheWayToSit(peel); i++)
                sim.Producer.Issue(ProducerMove.SeatRivals, peel, boo);
            Assert.IsTrue(sim.Producer.IsOnTheWayToSit(peel));
            peel.Execute(Decision.Idle);
            sim.Duet.Request();
            sim.Tick(SetStage.Frame);
            Assert.IsTrue(sim.Producer.IsOnTheWayToSit(peel));
            Assert.IsNull(peel.TargetObject);
            Assert.AreEqual("microphone", sim.Agents[2].TargetObject?.Id);
        }

        [TestCase("tired")]
        [TestCase("affinity")]
        [TestCase("trust")]
        [TestCase("shy")]
        public void ARefusalLeavesTheSoloAlone(string reason)
        {
            var sim = Open();
            int index = reason == "shy" ? 1 : 2;
            var guest = sim.Agents[index];
            if (reason == "shy")
                (guest.Position, sim.Agents[2].Position) = (sim.Agents[2].Position, guest.Position);
            guest.Needs.Set(NeedType.Energy, reason == "tired" ? 20 : 90);
            var feelings = guest.Relationships.With(sim.Agents[4].Name);
            feelings.Affinity = reason == "affinity" ? -10 : 0;
            feelings.Trust = reason == "trust" ? 24 : 70;
            sim.Duet.Request();
            Advance(sim, 1);
            sim = Reload(sim);
            Assert.AreEqual(1, sim.Duet.Refused);
            Assert.AreEqual(VelvetReaction.Refuse, sim.Duet.Reaction(sim.Agents[index]));
            Advance(sim, 20);
            Assert.AreEqual(0, sim.Duet.Completed);
            Assert.AreEqual("microphone", sim.Agents[4].UsingObject.Id);
            Assert.IsTrue(sim.Duet.CanAsk);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PausedInterruptionsAreSafeToSaveImmediately(bool onStage)
        {
            var sim = Open();
            sim.Duet.Request();
            sim.Tick(SetStage.Frame);
            if (onStage) Advance(sim, 10);
            Assert.AreEqual(onStage, sim.Duet.Singing);
            sim.Clock.SetSpeed(0);
            sim.Agents[4].Execute(Decision.GoTo(SetStage.At(sim, "piano")));
            sim = Reload(sim);
            Assert.AreEqual("Intermission", sim.Duet.Status);
            Assert.IsTrue(SetStage.At(sim, "harmony").IsAvailable);
            Assert.IsNull(sim.Agents[2].TargetObject);
            Assert.IsEmpty(Audience(sim));
            Assert.AreEqual("piano", sim.Agents[4].TargetObject.Id);
        }

        [Test]
        public void CancellingTheLeadReleasesTheHarmonyAndLeavesTheBoothPrivate()
        {
            var sim = Open();
            var booth = sim.Office.Objects.Single(o => o.Id == "confession_booth");
            var boo = sim.Agents[0];
            boo.Position = booth.UsePoint;
            boo.Execute(Decision.GoTo(booth));
            sim.Duet.Request();
            Advance(sim, 10);
            Assert.IsTrue(sim.Duet.Singing);
            Assert.IsTrue(sim.Privacy.IsConfessing(boo));
            Assert.AreEqual(VelvetReaction.None, sim.Duet.Reaction(boo));
            sim.Agents[4].Execute(Decision.Idle);
            Advance(sim, 1);
            Assert.AreEqual(0, sim.Duet.Completed);
            Assert.IsTrue(sim.Office.Objects.Single(o => o.Id == "harmony").IsAvailable);
        }
    }
}
