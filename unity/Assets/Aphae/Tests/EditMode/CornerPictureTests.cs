using System;
using System.IO;
using System.Text;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class CornerPictureTests
    {
        [Test]
        public void VisitorCanReachTheBarBelowTheRightPeg()
        {
            var pool = PlayableSetDefinition.Load("pool");
            var sim = PlayableSetBuilder.CreateSimulation(pool, 4);
            var who = sim.Agents[0];
            var spot = CornerPictures.VisitSpot(sim, who);
            Assert.IsNotNull(spot);
            who.Execute(Decision.GoTo(spot));
            Assert.IsNull(CornerPictures.VisitSpot(sim, sim.Agents[1]));
            for (int i = 0; i < 3600 && who.State == AgentState.Walking; i++)
                who.Tick(Simulation.FixedStep);
            Assert.AreSame(spot, who.UsingObject);
            Assert.IsNull(CornerPictures.VisitSpot(sim, sim.Agents[1]));
            // The Pool is rotated 180 degrees. Use the visible station,
            // not its navigation cell. The peg is at x=467 in 640 pixels.
            var bar = Array.Find(pool.stations, station => station.id == spot.Id);
            float pixelsPerUnit = 400f / 13.1f;
            Assert.AreEqual(467, 320 + CornerPictures.PegX * pixelsPerUnit, 1);
            Assert.Less(Math.Abs(-bar.useWorldX - CornerPictures.PegX) * pixelsPerUnit * 352 / 640, 34);
            Assert.Less(Math.Abs(bar.useWorldZ - 5.1f), 2);
        }

        [Test]
        public void PictureIsOccasionalAndTheGuestCanDecline()
        {
            var room = new CornerRhythm(PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 4));
            var talk = room.Talk;
            var who = room.Sim.Agents[2];
            foreach (var need in new[] { NeedType.Energy, NeedType.Hunger, NeedType.Social }) who.Needs.Set(need, 80);
            Assert.AreNotEqual(PoolTopic.Picture, talk.Ask(2, true).Second);
            var offer = talk.Ask(2, true);
            Assert.AreEqual(PoolTopic.Picture, offer.Second);
            Assert.AreNotEqual(PoolTopic.Picture, talk.Ask(2, true).Second);
            Assert.AreEqual(PoolTopic.Picture, talk.Answer(offer, true, false).topic);
            Assert.AreEqual(PoolTopic.ShyPicture, talk.Answer(offer, true, false, waryPicture: true).topic);
            who.Needs.Set(NeedType.Energy, 10);
            Assert.AreEqual(PoolTopic.Sleep, talk.Answer(offer, true, false).topic);
            for (int i = 0; i < 3; i++) talk.Poke(2);
            Assert.AreEqual(PoolTopic.Poked, talk.Answer(offer, true, false).topic);
        }

        [Test]
        public void OnlyPhotographWaterBetweenSwimmers()
        {
            bool Ready(float age) => CornerPictures.Ready(PictureKind.Splash, age, true, false, false);
            Assert.False(Ready(.39f));
            Assert.True(Ready(.4f));
            Assert.True(Ready(.82f));
            Assert.False(Ready(.83f));
        }

        [TestCase(PictureKind.Splash, .6f)]
        [TestCase(PictureKind.Drench, 1.3f)]
        [TestCase(PictureKind.Volley, 5.5f)]
        [TestCase(PictureKind.Spill, 2f)]
        [TestCase(PictureKind.WalkOff, 2.5f)]
        [TestCase(PictureKind.Truce, 1f)]
        [TestCase(PictureKind.Turn, 2f)]
        public void OnlyAfterLandingInAnOpenRoom(PictureKind kind, float age)
        {
            Assert.IsFalse(CornerPictures.Ready(kind, age, false, false, false));
            Assert.IsFalse(CornerPictures.Ready(kind, age, true, true, false));
            Assert.IsFalse(CornerPictures.Ready(kind, age, true, false, true));
            Assert.IsFalse(CornerPictures.Ready(kind, age - .5f, true, false, false));
            Assert.IsTrue(CornerPictures.Ready(kind, age, true, false, false));
            Assert.IsFalse(CornerPictures.Ready(kind, age + 1, true, false, false));
        }

        [Test]
        public void CaptionsFitTheWireAndNeverNameTheReason()
        {
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 4);
            foreach (PictureKind kind in Enum.GetValues(typeof(PictureKind)))
            {
                var shot = new CornerPicture(kind, 0, 1, null);
                string line = shot.Line(sim);
                Assert.IsNotEmpty(line);
                Assert.LessOrEqual(line.Split(' ').Length, 8);
                Assert.Less(Encoding.UTF8.GetByteCount(line), 64);
                Assert.AreEqual(kind == PictureKind.Party, shot.Includes(2));
                Assert.IsTrue(shot.Includes(0) && shot.Includes(1));
                StringAssert.DoesNotContain("secret", line.ToLowerInvariant());
            }
        }

        [Test]
        public void KeepOneWinnerAcrossAQuitAndLoseOnlyThePrintsIfDamaged()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var pool = PlayableSetDefinition.Load("pool");
            var store = new CornerSave(folder);
            var room = store.Open(pool, 4);
            var path = Path.Combine(folder, "corner.pictures");
            try
            {
                store.Write(room);
                var photos = store.Pictures;
                Assert.IsNull(photos.Front);
                photos.StartDay(11);
                byte[] Crop() => new byte[CornerPicture.Bytes];
                photos.Consider(PictureKind.Drink, 0, 1, 0, Crop);
                photos.Consider(PictureKind.Party, 0, 2, 0, Crop);
                photos.Consider(PictureKind.Truce, 1, 3, 0, Crop);
                photos.Consider(PictureKind.Spill, 2, 4, 0, () => throw new Exception("wasted crop"));
                store.Write(room);
                room = store.Open(pool, 55);
                photos = store.Pictures;
                photos.StartDay(11);
                Assert.AreEqual(PictureKind.Drink, photos.Front.Kind);
                Assert.IsNull(photos.Back);
                photos.StartDay(12);
                Assert.AreEqual(PictureKind.Truce, photos.Front.Kind);
                Assert.AreEqual(PictureKind.Drink, photos.Back.Kind);
                photos.Consider(PictureKind.Party, 0, 2, 0, Crop);
                store.Write(room);
                var original = File.ReadAllBytes(path);
                Assert.LessOrEqual(original.Length, CornerPictures.Limit);
                room = store.Open(pool, 55);
                photos = store.Pictures;
                photos.StartDay(12);
                photos.StartDay(10);
                Assert.AreEqual(PictureKind.Truce, photos.Front.Kind);
                photos.StartDay(16);
                Assert.AreEqual(PictureKind.Party, photos.Front.Kind);
                Assert.AreEqual(PictureKind.Truce, photos.Back.Kind);

                // A rejected main must not rotate over the file that recovered
                // the room, even when the accompanying pictures are good.
                string main = Path.Combine(folder, "corner.save");
                var backup = File.ReadAllBytes(main + ".before");
                File.WriteAllText(main, "broken");
                room = store.Open(pool, 55);
                Assert.AreEqual(4, room.Sim.Seed);
                Assert.AreEqual(PictureKind.Truce, store.Pictures.Front.Kind);
                store.Write(room);
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(main + ".before"));

                original[300] ^= 1;
                foreach (var bad in new[] { original, new byte[33], new byte[CornerPictures.Limit + 1] })
                {
                    File.WriteAllBytes(path, bad);
                    Assert.AreEqual(4, store.Open(pool, 55).Sim.Seed);
                    Assert.IsNull(store.Pictures.Front);
                }
            }
            finally
            {
                foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
            }
        }
    }
}
