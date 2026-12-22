using System;
using System.IO;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class CornerSaveTests
    {
        [Test]
        public void ClosingMidMomentLeavesTheEpisodeAlone()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string episode = Path.Combine(folder, SaveFile.Name);
                File.WriteAllText(episode, "mine");
                var store = new CornerSave(folder);
                var set = PlayableSetDefinition.Load("pool");
                var room = store.Open(set, 33);
                for (int i = 0; i < 900 && room.Moment == CornerMoment.None; i++) room.Tick(.1f, false);
                Assert.AreNotEqual(CornerMoment.None, room.Moment);
                store.Write(room);
                room.Tick(.1f, false);
                store.Write(room);
                var again = store.Open(set, 17);
                Assert.AreEqual(33, again.Sim.Seed);
                Assert.AreEqual(room.Sim.Clock.GameMinutes, again.Sim.Clock.GameMinutes);
                Assert.AreEqual(room.Time.age, again.Time.age);
                Assert.AreEqual(room.Moment, again.Moment);
                Assert.AreEqual(room.First.Id, again.First.Id);
                Assert.AreEqual("mine", File.ReadAllText(episode));
            }
            finally
            {
                foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
            }
        }
    }
}
