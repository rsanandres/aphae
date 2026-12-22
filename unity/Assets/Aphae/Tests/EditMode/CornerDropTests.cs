using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class CornerDropTests
    {
        static Simulation Pool() =>
            new CornerRhythm(PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 33)).Sim;

        [Test]
        public void EitherPersonCanSayNoWithoutWritingHistory()
        {
            var sim = Pool();
            AgentSim Who(string id) => sim.Agents.Single(a => a.Id == id);
            var boo = Who("alice");
            var peel = Who("emma");
            float now = sim.Clock.GameMinutes;
            var before = SavedGame.Write(sim.SetId, sim.Seed, new[] { new SavedGame.PlayedPlace(sim.SetId, sim) });
            for (int i = 0; i < 100; i++)
            {
                Assert.AreEqual(DropBeat.Rebuff, CornerDrop.Answer(peel, boo, now));
                Assert.AreEqual(DropBeat.Leave, CornerDrop.Answer(boo, peel, now));
                Assert.AreEqual(DropBeat.Toast, CornerDrop.Answer(boo, Who("bob"), now));
                Assert.AreEqual(DropBeat.Chat, CornerDrop.Answer(boo, Who("dave"), now));
                Assert.AreEqual(DropBeat.Play, CornerDrop.Answer(Who("bob"), peel, now));
            }
            CollectionAssert.AreEqual(before, SavedGame.Write(sim.SetId, sim.Seed, new[] { new SavedGame.PlayedPlace(sim.SetId, sim) }));
            boo.Relationships.With(peel.Name).Affinity = 20;
            Assert.AreEqual(DropBeat.Play, CornerDrop.Answer(boo, peel, now));
            boo.Memories.Add(new Memory(MemoryKind.ColdTalk, peel.Id, -SocialMemory.Threshold, now));
            Assert.AreEqual(DropBeat.Leave, CornerDrop.Answer(boo, peel, now));
        }

        [Test]
        public void DropFreesTheOldStationAndNeverStealsASeat()
        {
            var sim = Pool();
            var peel = sim.Agents.Single(a => a.Id == "emma");
            var ring = peel.UsingObject;
            var boo = sim.Agents.Single(a => a.Id == "alice");
            var bed = boo.UsingObject;
            CornerDrop.SetDown(sim, peel, bed.Position, bed.Id);
            Assert.IsTrue(ring.IsAvailable);
            Assert.IsTrue(bed.IsOccupiedBy(boo));
            Assert.IsTrue(sim.Nav.IsWalkable(peel.Position));
            Assert.IsFalse(peel.OffTheFloor);
            CornerDrop.SetDown(sim, peel, bed.Position, "lounger_left");
            Assert.AreEqual("lounger_left", peel.UsingObject.Id);
            CornerDrop.SetDown(sim, peel, bed.Position, ring.Id);
            Assert.AreSame(ring, peel.UsingObject);
            Assert.IsTrue(peel.InTheWater);
            Assert.IsEmpty(peel.Memories.All);
        }

        [Test]
        public void RepeatedDropsResumeWithNoGrudgeOrStrandedSwimmer()
        {
            var sim = Pool();
            var guest = sim.Agents.Single(a => a.Id == "bob");
            var host = sim.Agents.Single(a => a.Id == "emma");
            for (int i = 0; i < 20; i++)
            {
                CornerDrop.SetDown(sim, guest, host.Position, "ring_front");
                Assert.IsTrue(guest.InTheWater);
                CornerDrop.SetDown(sim, guest, host.Position);
                Assert.IsTrue(sim.Nav.IsWalkable(guest.Position));
            }
            var bytes = SavedGame.Write(sim.SetId, sim.Seed, new[] { new SavedGame.PlayedPlace(sim.SetId, sim) });
            var resumed = SavedGame.Read(bytes).Sim;
            Assert.IsTrue(resumed.Office.Objects.Single(o => o.Id == "ring_front").IsAvailable);
            foreach (var who in resumed.Agents)
            {
                Assert.IsEmpty(who.Memories.All);
                Assert.IsTrue(who.Relationships.All.Values.All(tie => tie.Affinity == 0));
            }
            Assert.IsFalse(resumed.Agents.Single(a => a.Id == "bob").OffTheFloor);
            Assert.IsTrue(resumed.Agents.Single(a => a.Id == "emma").InTheWater);
        }

        [TestCase(-4, -2, "alice", DropBeat.Swim)]
        [TestCase(-4, -2, "dave", DropBeat.Dry)]
        [TestCase(4, -1, "bob", DropBeat.Rest)]
        [TestCase(8, -1, "bob", DropBeat.Rest)]
        [TestCase(4, 4, "bob", DropBeat.Order)]
        [TestCase(2, 0, "bob", DropBeat.Land)]
        public void PoolTargets(float x, float z, string who, DropBeat expected) =>
            Assert.AreEqual(expected, CornerDrop.Place(x, z, who));
    }
}
