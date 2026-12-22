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
        public void WarmMemoriesCannotMaskALiveGrudgeOnEitherSideOfADrop()
        {
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 33);
            var boo = sim.Agents.Single(a => a.Id == "alice");
            var dot = sim.Agents.Single(a => a.Id == "bob");
            float now = sim.Clock.GameMinutes;
            Assert.AreEqual(DropBeat.Toast, CornerDrop.Answer(boo, dot, now));
            boo.Memories.Add(new Memory(MemoryKind.LeakedMine, dot.Id, Secrets.LeakedMine, now));
            for (int i = 0; i < 3; i++)
                boo.Memories.Add(new Memory(MemoryKind.GoodTalk, dot.Id, SocialMemory.GoodTalk, now));
            var room = new CornerRhythm(sim, new CornerRhythm.Timing());
            Assert.Greater(boo.Memories.FeelingAbout(dot.Id, now), -SocialMemory.Threshold);
            Assert.True(room.AtOdds(boo, dot));
            Assert.AreEqual(DropBeat.Leave, CornerDrop.Answer(boo, dot, now));
            Assert.AreEqual(DropBeat.Rebuff, CornerDrop.Answer(dot, boo, now));
            Assert.AreEqual(DropBeat.Toast, CornerDrop.Answer(boo, dot, now + 30000));
        }

        [Test]
        public void RingAndWetSideOfTheEdgeGetWaterAnswersButMonaStaysDry()
        {
            var sim = Pool();
            var mona = sim.Agents.Single(a => a.Id == "dave");
            var dot = sim.Agents.Single(a => a.Id == "bob");
            var ring = sim.Agents.Single(a => a.Id == "emma");
            var edge = sim.Agents.Single(a => a.Id == "clara");
            float now = sim.Clock.GameMinutes;
            bool wet = CornerDrop.Water(.84f - 2.15f, -.7f);
            Assert.IsTrue(wet);
            Assert.AreEqual(DropBeat.Dry, CornerDrop.Answer(mona, ring, now));
            Assert.AreEqual(DropBeat.Dry, CornerDrop.Answer(mona, edge, now, overWater: wet));
            Assert.AreEqual(DropBeat.Play, CornerDrop.Answer(dot, edge, now, overWater: wet));
            Assert.AreEqual(DropBeat.WaterBall, CornerDrop.Answer(dot, ring, now, DropBeat.Play));
            Assert.IsFalse(CornerDrop.Water(.84f + 2.15f, -.7f));
            Assert.IsFalse(CornerDrop.Water(1.65f, -.7f));
        }

        [Test]
        public void EvenCloseFriendsHaveDifferentFavouritesAndTakeTurns()
        {
            var sim = Pool();
            var answers = new System.Collections.Generic.HashSet<DropBeat>();
            foreach (var a in sim.Agents)
            foreach (var b in sim.Agents)
            {
                if (a == b) continue;
                a.Relationships.With(b.Name).Affinity = b.Relationships.With(a.Name).Affinity = 90;
                a.Relationships.With(b.Name).Trust = b.Relationships.With(a.Name).Trust = 100;
                var last = DropBeat.Land;
                for (int i = 0; i < 4; i++)
                {
                    var answer = CornerDrop.Answer(a, b, sim.Clock.GameMinutes, last);
                    if (answer == DropBeat.Dry) break;
                    Assert.AreNotEqual(last, answer, a.Id + " with " + b.Id);
                    answers.Add(answer);
                    last = answer;
                }
            }
            CollectionAssert.IsSubsetOf(new[] { DropBeat.Chat, DropBeat.Dance, DropBeat.Rally,
                DropBeat.Toast, DropBeat.Play, DropBeat.WaterBall }, answers);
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
