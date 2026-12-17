using System;
using System.IO;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>The save in its folder: what is written, what is found again, and that nothing of a player's is ever lost. Each test has a folder of its own.</summary>
    public class SaveFileTests
    {
        static byte[] _one, _two, _places;
        string _folder;

        [SetUp]
        public void Folder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "aphae-save-tests", Guid.NewGuid().ToString("N"));
            if (_one != null)
                return;
            var sim = SaveStage.Open("studio", 3);
            for (int frame = 0; frame < 4000; frame++)
                SaveStage.Play(sim, frame);
            _one = SaveStage.Save("studio", sim);
            for (int frame = 4000; frame < 8000; frame++)
                SaveStage.Play(sim, frame);
            _two = SaveStage.Save("studio", sim);
            _places = SavedGame.Write("studio", 3, new[] { new SavedGame.PlayedPlace("studio", sim), new SavedGame.PlayedPlace("arcade", SaveStage.Open("arcade", 3)) });
        }

        const string New = "game.new.0123456789ab.save"; // of a run that is over
        void WrittenAgo(string name, double seconds) => File.SetLastWriteTimeUtc(At(name), DateTime.UtcNow.AddSeconds(-seconds));

        string At(string name) => Path.Combine(_folder, name);
        string[] Files() => Directory.GetFiles(_folder).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        byte[] Bytes(string name) => File.ReadAllBytes(At(name));
        // The one file that was put aside for this reason.
        byte[] Aside(string what) => Bytes(Files().Single(n => n.StartsWith("game 2") && n.EndsWith(what + ".save")));

        void Put(string name, byte[] bytes)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllBytes(At(name), bytes);
        }

        SaveFile Look(Func<string, PlayableSetDefinition> load = null)
        {
            var file = new SaveFile(_folder, load);
            file.Look();
            return file;
        }

        static byte[] Broken(byte[] save, int at = 400)
        {
            save = (byte[])save.Clone();
            save[at] ^= 8;
            return save;
        }

        static byte[] FromLater(byte[] save)
        {
            save = (byte[])save.Clone();
            save[8] = (byte)(SavedGame.Format + 1);
            using (var sha = System.Security.Cryptography.SHA256.Create())
                Array.Copy(sha.ComputeHash(save, 0, 12), 0, save, 12, 4);
            return save;
        }

        // With somebody in it whom this version does not know. Its checks are right.
        static byte[] FromEarlier(byte[] save)
        {
            save = (byte[])save.Clone();
            int at = 16 + 36 + BitConverter.ToInt32(save, 16) + 36;
            save[save.AsSpan(at).IndexOf(System.Text.Encoding.UTF8.GetBytes("alice")) + at] = (byte)'z';
            using (var sha = System.Security.Cryptography.SHA256.Create())
                Array.Copy(sha.ComputeHash(save, at, BitConverter.ToInt32(save, at - 36)), 0, save, at - 32, 32);
            return save;
        }

        static byte[] Made(string how, byte[] save) => how switch { "damaged" => Broken(save), "older" => FromEarlier(save), "newer" => FromLater(save), _ => save };

        static float Time(SaveFile file) => file.Game.Sim.Clock.GameMinutes;
        static float TimeOf(byte[] save) => SavedGame.Read(save).Sim.Clock.GameMinutes;

        [Test]
        public void NothingThereIsNoSaveAndLookingMakesNothing()
        {
            var file = Look();
            Assert.AreEqual(SaveFound.None, file.Found);
            Assert.IsNull(file.Game);
            Assert.IsFalse(Directory.Exists(_folder));
        }

        [Test]
        public void WhatWasWrittenIsFoundAndTheOneBeforeIsKept()
        {
            var file = Look();
            file.Write(_one);
            CollectionAssert.AreEqual(new[] { SaveFile.Name }, Files());
            file.Write(_two);
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.BackupName));
            Assert.AreEqual(2, Files().Length);
            file = Look();
            Assert.AreEqual(SaveFound.Good, file.Found);
            Assert.AreEqual(TimeOf(_two), Time(file));
            CollectionAssert.IsEmpty(SaveLines.About(file.Found, file.Game));
        }

        [Test]
        public void ADamagedSaveGoesBackToTheOneBeforeAndBothAreKept()
        {
            Put(SaveFile.BackupName, _one);
            Put(SaveFile.Name, Broken(_two));
            var file = Look();
            Assert.AreEqual(SaveFound.OneBefore, file.Found);
            Assert.AreEqual(TimeOf(_one), Time(file));
            CollectionAssert.AreEqual(new[] { SaveLines.OneBefore }, SaveLines.About(file.Found, file.Game));
            Assert.AreEqual(2, Files().Length, "looking changes nothing");

            file.Write(_two);
            CollectionAssert.AreEqual(Broken(_two), Aside("damaged"));
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.BackupName), "the good one was lost to the damaged one");
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
        }

        [Test]
        public void TwoDamagedSavesAreBothPutAside()
        {
            Put(SaveFile.BackupName, Broken(_one));
            Put(SaveFile.Name, _two.Take(500).ToArray());
            var file = Look();
            Assert.AreEqual(SaveFound.Damaged, file.Found);
            Assert.IsNull(file.Game);
            CollectionAssert.AreEqual(new[] { SaveLines.Damaged }, SaveLines.About(file.Found, file.Game));
            file.Write(_one);
            file.Write(_two);
            Assert.AreEqual(4, Files().Length);
            CollectionAssert.AreEquivalent(new[] { 500, _one.Length }, Files().Where(n => n.EndsWith("damaged.save") || n.EndsWith("damaged 2.save")).Select(n => Bytes(n).Length));
        }

        [Test]
        public void ANewerSaveIsLeftAloneUntilThereIsAnotherAndThenPutAside()
        {
            byte[] later = FromLater(_two);
            Put(SaveFile.Name, later);
            var file = Look();
            Assert.AreEqual(SaveFound.Newer, file.Found);
            CollectionAssert.AreEqual(new[] { SaveLines.Newer }, SaveLines.About(file.Found, file.Game));
            CollectionAssert.AreEqual(new[] { SaveFile.Name }, Files());
            file.Write(_one);
            CollectionAssert.AreEqual(later, Aside("newer"));
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.Name));
        }

        [TestCase("damaged", SaveFound.OneBefore, SaveLines.OneBefore)]
        [TestCase("older", SaveFound.OneBeforeOlder, "Your last save is from an older version. The file is kept, and this is the one before it.")]
        [TestCase("newer", SaveFound.OneBeforeNewer, "Your last save is from a newer version. The file is kept, and this is the one before it.")]
        public void AGoodOneBeforeIsGoneOnFromAndOnlyTheLastIsPutAside(string how, SaveFound found, string line)
        {
            byte[] last = Made(how, _two);
            Put(SaveFile.Name, last);
            Put(SaveFile.BackupName, _one);
            var file = Look();
            Assert.AreEqual(found, file.Found);
            Assert.AreEqual(TimeOf(_one), Time(file));
            CollectionAssert.AreEqual(new[] { line }, SaveLines.About(file.Found, file.Game));
            Assert.IsTrue(file.PutsAside);
            CollectionAssert.AreEqual(last, Bytes(SaveFile.Name), "looking changes nothing");
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.BackupName), "looking changes nothing");

            file.Write(_places);
            Assert.IsFalse(file.PutsAside);
            CollectionAssert.AreEqual(last, Aside(how));
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.BackupName));
            CollectionAssert.AreEqual(_places, Bytes(SaveFile.Name));
            Assert.AreEqual(3, Files().Length);
        }

        [Test]
        public void EachOfTwoUnreadableSavesIsPutAsideUnderTheWordThatFitsIt(
            [Values("damaged", "older", "newer")] string last, [Values("damaged", "older", "newer")] string before)
        {
            Put(SaveFile.Name, Made(last, _two));
            Put(SaveFile.BackupName, Made(before, _one));
            var file = Look();
            Assert.IsNull(file.Game);
            Assert.AreEqual(last == "damaged" ? before : last, file.Found.ToString().ToLowerInvariant());
            file.Write(_places);
            Assert.AreEqual(3, Files().Length);
            foreach (var (how, save) in new[] { (last, _two), (before, _one) })
                Assert.IsTrue(Files().Any(n => n.StartsWith("game 2") && n.Contains(how) && Bytes(n).SequenceEqual(Made(how, save))), how);
        }

        [Test]
        public void AnUnreadableOneBeforeIsPutAsideWhenTheLastIsGood([Values("damaged", "older", "newer")] string how)
        {
            Put(SaveFile.Name, _one);
            Put(SaveFile.BackupName, Made(how, _two));
            var file = Look();
            Assert.AreEqual(SaveFound.Good, file.Found);
            CollectionAssert.IsEmpty(SaveLines.About(file.Found, file.Game));
            Assert.IsFalse(file.PutsAside, "nothing the player goes on from moves, so it need not wait");
            file.Write(_places);
            CollectionAssert.AreEqual(Made(how, _two), Aside(how));
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.BackupName));
            CollectionAssert.AreEqual(_places, Bytes(SaveFile.Name));
        }

        [Test]
        public void WhatIsLeftOfAPlaceInTheOneBeforeIsKeptToo()
        {
            Put(SaveFile.Name, Broken(_two));
            Put(SaveFile.BackupName, Broken(_places, _places.Length - 50));
            var file = Look();
            CollectionAssert.AreEqual(new[] { "arcade" }, file.Game.StartFresh);
            file.Write(_one);
            Assert.AreEqual(2, Files().Count(n => n.Contains("damaged")));
        }

        [Test]
        public void AnOlderSaveIsPutAsideToo()
        {
            Put(SaveFile.Name, _one);
            var file = Look(id => { var set = PlayableSetDefinition.Load(id); set.spawns = set.spawns.Skip(1).ToArray(); return set; });
            Assert.AreEqual(SaveFound.Older, file.Found);
            CollectionAssert.AreEqual(new[] { SaveLines.Older }, SaveLines.About(file.Found, file.Game));
            file.Write(_two);
            CollectionAssert.AreEqual(_one, Aside("older"));
        }

        [Test]
        public void APlaceThatChangedIsNamedAndWhatWasInItIsKept()
        {
            Put(SaveFile.Name, _places);
            var file = Look(id => { var set = PlayableSetDefinition.Load(id); if (id == "arcade") set.spawns = set.spawns.Skip(1).ToArray(); return set; });
            Assert.AreEqual(SaveFound.Good, file.Found);
            CollectionAssert.AreEqual(new[] { "The Arcade has changed since your save, so it starts fresh." }, SaveLines.About(file.Found, file.Game));
            file.Write(_one);
            CollectionAssert.AreEqual(_places, Aside("older"));
        }

        [Test]
        public void APlaceThatIsDamagedIsNotSaidToHaveChanged()
        {
            byte[] save = Broken(_places, _places.Length - 50);
            Put(SaveFile.Name, save);
            var file = Look();
            Assert.AreEqual(SaveFound.Good, file.Found);
            CollectionAssert.AreEqual(new[] { "The Arcade couldn't be read from your save, so it starts fresh." }, SaveLines.About(file.Found, file.Game));
            file.Write(_one);
            CollectionAssert.AreEqual(save, Aside("damaged"));
        }

        [Test]
        public void AGameKilledBetweenTheOldOneAndTheNewOneLosesNothing()
        {
            Put(SaveFile.BackupName, _one);
            Put(New, _two);
            var file = Look();
            Assert.AreEqual(SaveFound.Good, file.Found);
            Assert.AreEqual(TimeOf(_two), Time(file));
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
        }

        [Test]
        public void AHalfWrittenNewOneIsNotUsed()
        {
            Put(SaveFile.Name, _one);
            Put(New, _two.Take(900).ToArray());
            WrittenAgo(New, 120);
            Assert.AreEqual(TimeOf(_one), Time(Look()));
            var file = Look();
            file.Write(_two);
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
            Assert.AreEqual(2, Files().Length);
        }

        // --- A file that is too long for a save ---

        [Test]
        public void AFileThatIsTooLongIsNotReadAndStillPutAside([Values] bool anotherCopySaves)
        {
            const long length = 3L * 1000 * 1000 * 1000; // a hole: it takes no room on the disk
            Put(SaveFile.Name, _one);
            using (var stream = new FileStream(At(SaveFile.Name), FileMode.Open))
                stream.SetLength(length);
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var file = Look();
                Assert.AreEqual(SaveFound.Damaged, file.Found);
                if (anotherCopySaves)
                {
                    Look().Write(_two);
                    Assert.Throws<SaveTakenException>(() => file.Write(_places));
                    CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
                }
                else
                {
                    file.Write(_places);
                    CollectionAssert.AreEqual(_places, Bytes(SaveFile.Name));
                }
                Assert.Less(clock.ElapsedMilliseconds, 1000, "it read the file");
                string aside = Files().Single(n => n.EndsWith("damaged.save"));
                Assert.AreEqual(length, new FileInfo(At(aside)).Length);
            }
            finally
            {
                foreach (string name in Files())
                    if (new FileInfo(At(name)).Length == length)
                        File.Delete(At(name));
            }
        }

        // --- Two copies of the game ---

        [Test]
        public void TheSecondOfTwoCopiesLeavesTheFirstOnesSaveAlone([Values] bool thereWasOne)
        {
            if (thereWasOne)
                Put(SaveFile.Name, _one);
            SaveFile first = Look(), second = Look();
            first.Write(_two);
            string[] files = Files();
            for (int i = 0; i < 2; i++)
            {
                Assert.Throws<SaveTakenException>(() => second.Write(_places));
                CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
                CollectionAssert.AreEqual(files, Files(), "it left something behind, or took something away");
            }
            first.Write(_one);
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.Name));
        }

        [Test]
        public void AFileThatWasNotLookedAtIsNotAnotherCopys()
        {
            Put(SaveFile.Name, _one);
            var file = new SaveFile(_folder);
            file.LookPast();
            Assert.AreEqual(SaveFound.None, file.Found);
            file.Write(_two);
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.BackupName));

            file = new SaveFile(_folder);
            file.LookPast();
            Look().Write(_one);
            Assert.Throws<SaveTakenException>(() => file.Write(_places));
        }

        [Test]
        public void ItsOwnSaveIsNeverAnotherCopys()
        {
            var file = Look();
            file.Write(_one);
            // The swap goes wrong.
            Directory.CreateDirectory(At(SaveFile.BackupName + "/in the way"));
            for (int i = 0; i < 2; i++)
                Assert.IsNotInstanceOf<SaveTakenException>(Assert.Catch<Exception>(() => file.Write(_two)));
            Directory.Delete(At(SaveFile.BackupName), true);
            if (!File.Exists(At(SaveFile.Name)))
                File.WriteAllBytes(At(SaveFile.Name), _one);
            // The old one has gone, and the new one gets there by somebody else's hand.
            File.Move(At(SaveFile.Name), At(SaveFile.BackupName));
            Assert.AreEqual(TimeOf(_two), Time(Look()));
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
            file.Write(_places);
            file.Write(_one);
            CollectionAssert.AreEqual(_places, Bytes(SaveFile.BackupName));
            // The player clears the folder.
            File.Delete(At(SaveFile.Name));
            file.Write(_two);
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
        }

        [Test]
        public void AFolderThatCannotBeReadIsNotAnotherCopy([Values] bool fromTheStart)
        {
            Put(SaveFile.Name, _one);
            Put(SaveFile.BackupName, _two);
            var file = fromTheStart ? null : Look();
            Mode("000");
            try
            {
                if (CanStillBeRead())
                    Assert.Ignore("nothing is locked for this user");
                file ??= Look();
                Assert.IsNotInstanceOf<SaveTakenException>(Assert.Catch<Exception>(() => file.Write(_places)));
            }
            finally
            {
                Mode("700");
            }
            file.Write(_places);
            CollectionAssert.AreEqual(_places, Bytes(SaveFile.Name));
            Assert.IsTrue(Files().Any(n => Bytes(n).SequenceEqual(_one)), "the last one is lost");
            if (fromTheStart)
                Assert.IsTrue(Files().Any(n => Bytes(n).SequenceEqual(_two)), "nobody could see whether it was any good, and it is lost");
        }

        bool CanStillBeRead()
        {
            try
            {
                return Bytes(SaveFile.Name) != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        void Mode(string mode)
        {
            if (Path.DirectorySeparatorChar != '/')
                return;
            using (var chmod = System.Diagnostics.Process.Start("/bin/chmod", $"{mode} \"{_folder}\""))
                chmod.WaitForExit();
        }

        [Test]
        public void ANewOneThatAnotherCopyIsPuttingInPlaceIsLeftToIt()
        {
            Put(SaveFile.BackupName, _one);
            Put(New, _two);
            var other = System.Threading.Tasks.Task.Run(() =>
            {
                System.Threading.Thread.Sleep(200);
                File.Move(At(New), At(SaveFile.Name));
            });
            var file = Look();
            Assert.IsTrue(other.IsCompleted, "it did not wait");
            other.Wait(); // it would throw if its file had been taken from it
            Assert.AreEqual(SaveFound.Good, file.Found);
            Assert.AreEqual(TimeOf(_two), Time(file));
            file.Write(_places);
        }

        [Test]
        public void ANewOneFromBeforeTheLastSaveIsNotGoneOnFrom()
        {
            Put(SaveFile.BackupName, _two);
            Put(New, _one);
            WrittenAgo(New, 3600);
            var file = Look();
            Assert.AreEqual(SaveFound.OneBefore, file.Found);
            Assert.AreEqual(TimeOf(_two), Time(file));
        }

        [Test]
        public void WhatKilledGamesLeftBehindGoesWithTheNextSaveAndNothingElseDoes()
        {
            Put(SaveFile.Name, _one);
            for (int i = 0; i < 5; i++)
            {
                Put($"game.new.{i}.save", i % 2 == 0 ? _two : _two.Take(700).ToArray());
                WrittenAgo($"game.new.{i}.save", 120);
            }
            string kept = "game 2026-12-16 14-05-33 damaged.save";
            Put(kept, _two);
            WrittenAgo(kept, 3600);
            Put(New, _two.Take(700).ToArray()); // another copy is at it
            var file = Look();
            Assert.AreEqual(8, Files().Length, "looking removes nothing");
            file.Write(_places);
            CollectionAssert.AreEquivalent(new[] { SaveFile.Name, SaveFile.BackupName, kept, New }, Files());
        }

        [Test]
        public void WhenItCannotBeWrittenTheOldOneStays()
        {
            Put(SaveFile.Name, _one);
            var file = Look();
            Directory.CreateDirectory(At(file.NewName)); // something is in the way
            Assert.Catch<Exception>(() => file.Write(_two));
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.Name));
        }

        [Test]
        public void ABrokenSaveStaysWhereItIsWhenItsReplacementCannotBeWritten()
        {
            Put(SaveFile.Name, Broken(_one));
            var file = Look();
            Directory.CreateDirectory(At(file.NewName));
            Assert.Catch<Exception>(() => file.Write(_two));
            CollectionAssert.AreEqual(new[] { SaveFile.Name }, Files());
        }

        [Test]
        public void TheTitleSaysWhereTheGameWasLeft()
        {
            foreach (var (place, words) in new[] { ("studio", "the Studio"), ("velvet", "Velvet"), ("arcade", "the Arcade"), ("pool", "the Pool"), ("story_room", "the Story room"), ("office", "the Office") })
                Assert.AreEqual("Day 1, 08:00, " + words, SaveLines.Left(SavedGame.Read(SaveStage.Save(place, SaveStage.Open(place, 1)))));
        }
    }
}
