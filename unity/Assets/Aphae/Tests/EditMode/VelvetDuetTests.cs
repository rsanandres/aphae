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

        static Simulation Reload(Simulation sim)
        {
            var bytes = SavedGame.Write("velvet", sim.Seed, new[] { new SavedGame.PlayedPlace("velvet", sim) });
            var loaded = SavedGame.Read(bytes);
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

        [TestCase(true)]
        [TestCase(false)]
        public void ARefusalLeavesTheSoloAlone(bool tired)
        {
            var sim = Open();
            var guest = sim.Agents[2];
            if (tired) guest.Needs.Set(NeedType.Energy, 20);
            else guest.Relationships.With(sim.Agents[4].Name).Affinity = -10;
            sim.Duet.Request();
            Advance(sim, 1);
            sim = Reload(sim);
            Assert.AreEqual(1, sim.Duet.Refused);
            Assert.AreEqual(VelvetReaction.Refuse, sim.Duet.Reaction(sim.Agents[2]));
            Advance(sim, 20);
            Assert.AreEqual(0, sim.Duet.Completed);
            Assert.AreEqual("microphone", sim.Agents[4].UsingObject.Id);
            Assert.IsTrue(sim.Duet.CanAsk);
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
