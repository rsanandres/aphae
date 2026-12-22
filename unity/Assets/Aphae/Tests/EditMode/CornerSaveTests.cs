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
        public void RejectsImpossibleClocksAndOversizedFilesButKeepsOverdueTimers()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var store = new CornerSave(folder);
            var pool = PlayableSetDefinition.Load("pool");
            string path = Path.Combine(folder, "corner.save");
            try
            {
                var room = store.Open(pool, 33);
                room.Time.next = -2;
                room.Time.big = -3000;
                room.Time.last = CornerMoment.Drench;
                room.Time.age = 12;
                store.Write(room);
                var again = store.Open(pool, 17);
                Assert.AreEqual(33, again.Sim.Seed);
                Assert.AreEqual(CornerMoment.None, again.Acting, "do not restart the throw on resume");
                void Reject(Action<CornerRhythm.Timing> change)
                {
                    var bad = store.Open(pool, 17);
                    change(bad.Time);
                    bad.Time.roll = 42;
                    store.Write(bad);
                    Assert.AreEqual(33, store.Open(pool, 17).Time.roll);
                    File.Copy(path + ".before", path, true);
                }
                Reject(t => t.big = float.MaxValue);
                Reject(t => t.next = 500);
                Reject(t => t.spread = -1);
                Reject(t => t.moved[0] = room.Sim.Clock.GameMinutes + 1);
                using (var file = File.OpenWrite(path)) file.SetLength(9 * 1024 * 1024);
                File.Delete(path + ".before");
                Assert.AreEqual(17, store.Open(pool, 17).Sim.Seed);
            }
            finally
            {
                foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
            }
        }

        [Test]
        public void APreTalkHeaderOpensAndThenRemembersTheCheckIn()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var store = new CornerSave(folder);
            var pool = PlayableSetDefinition.Load("pool");
            try
            {
                store.Write(store.Open(pool, 33));
                string path = Path.Combine(folder, "corner.save");
                byte[] body;
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    reader.ReadString();
                    body = reader.ReadBytes((int)(reader.BaseStream.Length - reader.BaseStream.Position));
                }
                using (var writer = new BinaryWriter(File.Create(path)))
                {
                    writer.Write("{\"roll\":33,\"age\":100,\"next\":15,\"last\":0}");
                    writer.Write(body);
                }
                var room = store.Open(pool, 17);
                Assert.AreEqual(33, room.Sim.Seed);
                Assert.AreEqual(PoolTopic.Fine, room.Talk.Answer(room.Talk.Ask(0), false, false).topic);
                store.Write(room);
                var again = store.Open(pool, 17);
                Assert.AreEqual(PoolTopic.Habit, again.Talk.Answer(again.Talk.Ask(0), false, false).topic);
            }
            finally
            {
                foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
            }
        }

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
                // A torn write never replaces the last complete save.
                string path = Path.Combine(folder, "corner.save");
                File.WriteAllText(path + ".new", "partial");
                Assert.AreEqual(again.Time.age, store.Open(set, 17).Time.age);
                // An unreadable current file falls back to the previous beat.
                var bytes = File.ReadAllBytes(path);
                using (var reader = new BinaryReader(new MemoryStream(bytes)))
                {
                    reader.ReadString(); // timing, then the normal SavedGame header
                    BitConverter.GetBytes(SavedGame.Format - 1).CopyTo(bytes, (int)reader.BaseStream.Position + 8);
                }
                File.WriteAllBytes(path, bytes);
                Assert.AreEqual(0, store.Open(set, 17).Time.age);
                File.WriteAllText(path, "bad");
                var before = store.Open(set, 17);
                Assert.AreEqual(33, before.Sim.Seed);
                Assert.AreEqual(0, before.Time.age);
                var backup = File.ReadAllBytes(path + ".before");
                store.Write(before);
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".before"));
                Assert.AreEqual("bad", File.ReadAllText(Directory.GetFiles(folder, "corner.save.unreadable-*")[0]));
                Assert.AreEqual("mine", File.ReadAllText(episode));
            }
            finally
            {
                foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
            }
        }

        [Test]
        public void ANewerRoomAndItsDamagedBackupSurviveStartingFresh()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var set = PlayableSetDefinition.Load("pool");
            var store = new CornerSave(folder);
            string path = Path.Combine(folder, "corner.save");
            try
            {
                store.Write(store.Open(set, 33));
                var newer = File.ReadAllBytes(path);
                using (var reader = new BinaryReader(new MemoryStream(newer)))
                {
                    reader.ReadString();
                    int start = (int)reader.BaseStream.Position;
                    newer[start + 8] = (byte)(SavedGame.Format + 1);
                    using var sha = System.Security.Cryptography.SHA256.Create();
                    Array.Copy(sha.ComputeHash(newer, start, 12), 0, newer, start + 12, 4);
                }
                File.WriteAllBytes(path, newer);
                File.WriteAllText(path + ".before", "broken");
                var fresh = store.Open(set, 17);
                Assert.AreEqual(17, fresh.Sim.Seed);
                CollectionAssert.AreEqual(newer, File.ReadAllBytes(path));
                Assert.AreEqual("broken", File.ReadAllText(path + ".before"));
                store.Write(fresh);
                store.Write(fresh);
                Assert.AreEqual(17, store.Open(set, 99).Sim.Seed);
                CollectionAssert.AreEqual(newer, File.ReadAllBytes(Directory.GetFiles(folder, "corner.save.unreadable-*")[0]));
                Assert.AreEqual("broken", File.ReadAllText(Directory.GetFiles(folder, "corner.save.before.unreadable-*")[0]));
            }
            finally
            {
                foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
            }
        }
    }
}
