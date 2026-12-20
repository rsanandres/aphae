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
            _now = 0;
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

        const string New = "game.new.0123456789ab.save"; // of a run of an earlier version, whose names do not say what it comes after

        // Every time a file could have with the clock set forward or back. None of them may make a difference.
        static readonly double[] SetClocks = { -400 * 86400.0, -30, 120, 400 * 86400.0 };
        void WrittenAgo(string name, double seconds) => File.SetLastWriteTimeUtc(At(name), DateTime.UtcNow.AddSeconds(-seconds));

        // As a run names it that finds these two files there.
        static string NewAfter(byte[] last, byte[] before, int number = 1, string run = "0123456789ab")
        {
            string Short(byte[] save)
            {
                if (save == null)
                    return "none";
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    return string.Concat(sha.ComputeHash(save).Take(6).Select(b => b.ToString("x2")));
            }
            return $"game.new.{run}.{number}.{Short(last)}.{Short(before)}.save";
        }

        // A run with a clock that the test moves.
        long _now;
        SaveFile LookWithAClock()
        {
            var file = new SaveFile(_folder, null, () => _now);
            file.Look();
            return file;
        }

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
            Assert.AreEqual(2, Files().Length, string.Join(", ", Files()));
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
        public void AGameKilledBetweenTheOldOneAndTheNewOneLosesNothing([ValueSource(nameof(SetClocks))] double ago, [Values(-3600, 3600)] double backupAgo)
        {
            string left = NewAfter(_one, _places);
            Put(SaveFile.BackupName, _one);
            Put(left, _two);
            WrittenAgo(left, ago);
            WrittenAgo(SaveFile.BackupName, backupAgo);
            var file = Look();
            Assert.AreEqual(SaveFound.Good, file.Found);
            Assert.AreEqual(TimeOf(_two), Time(file));
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.BackupName));
            Assert.AreEqual(2, Files().Length, string.Join(", ", Files()));
        }

        // Every way a swap can have been cut short. Each time there is a later one to go on from.
        [TestCase("the first save of all")]
        [TestCase("a bad last one was put aside, and the one before is good")]
        [TestCase("two bad ones were put aside")]
        [TestCase("the one before is damaged")]
        public void ASwapThatWasCutShortIsFinished(string how)
        {
            string left = New;
            byte[] bad = Broken(_one);
            switch (how)
            {
                case "the first save of all":
                    left = NewAfter(null, null);
                    break;
                case "a bad last one was put aside, and the one before is good":
                    left = NewAfter(bad, _one);
                    Put("game 2026-12-16 14-05-33 damaged.save", bad);
                    Put(SaveFile.BackupName, _one);
                    break;
                case "two bad ones were put aside":
                    left = NewAfter(bad, Broken(_places));
                    break;
                case "the one before is damaged":
                    left = NewAfter(_places, _places);
                    Put(SaveFile.BackupName, bad);
                    break;
            }
            Put(left, _two);
            WrittenAgo(left, 3600);
            var file = Look();
            Assert.AreEqual(SaveFound.Good, file.Found);
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
        }

        [Test]
        public void AnOldLeftoverDoesNotComeBackWhenThereIsABetterOne([ValueSource(nameof(SetClocks))] double ago)
        {
            // From when neither of them was there yet.
            string old = NewAfter(Broken(_one), _places, 7);
            Put(SaveFile.BackupName, _two);
            Put(old, _one);
            WrittenAgo(old, ago);
            var file = Look();
            Assert.AreEqual(SaveFound.OneBefore, file.Found);
            Assert.AreEqual(TimeOf(_two), Time(file));
            Assert.IsFalse(File.Exists(At(SaveFile.Name)));
        }

        [Test]
        public void OfTwoLeftoversTheLaterOneIsGoneOnFrom([ValueSource(nameof(SetClocks))] double ago, [Values] bool sameSave)
        {
            // Two games in a row were killed. The second saw what the first had left. Or it was one save later.
            string first = NewAfter(_places, Broken(_places), 1, "ffffffffffff"), second = sameSave ? NewAfter(_places, Broken(_places), 2) : NewAfter(_one, _places);
            Put(SaveFile.BackupName, _places);
            Put(first, _one);
            Put(second, _two);
            WrittenAgo(first, ago);
            var file = Look();
            Assert.AreEqual(SaveFound.Good, file.Found);
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
        }

        [Test]
        public void WhenItCannotBeToldTheGoodOneIsOpenedAndTheOtherIsKept([ValueSource(nameof(SetClocks))] double ago)
        {
            Put(SaveFile.BackupName, _one);
            Put(New, _two);
            WrittenAgo(New, ago);
            var file = LookWithAClock();
            Assert.AreEqual(SaveFound.OneBefore, file.Found);
            Assert.AreEqual(TimeOf(_one), Time(file));
            Assert.IsTrue(File.Exists(At(New)), "looking changes nothing");
            foreach (byte[] save in new[] { _places, _one, _places })
            {
                file.Write(save);
                _now += 61000;
            }
            CollectionAssert.AreEqual(_two, Aside("unfinished"));
        }

        [Test]
        public void AloneAnyWholeOneIsGoneOnFrom()
        {
            Put(New, _two);
            Put("game.new.ba9876543210.save", _one);
            WrittenAgo(New, 3600);
            var file = Look();
            Assert.AreEqual(SaveFound.Good, file.Found);
            Assert.AreEqual(TimeOf(_two), Time(file), "the one that got further");
            file.Write(_places);
            CollectionAssert.AreEqual(_one, Aside("unfinished"));
        }

        [Test]
        public void NextToABadLastOneAWholeNewOneIsKept()
        {
            byte[] bad = Broken(_one);
            string later = NewAfter(_places, _one), old = NewAfter(_places, _places);
            Put(SaveFile.Name, bad);
            Put(SaveFile.BackupName, _one);
            Put(later, _two);
            Put(old, _places);
            Assert.AreEqual(4, Files().Length);
            var file = Look();
            Assert.AreEqual(SaveFound.OneBefore, file.Found);
            file.Write(_places);
            CollectionAssert.AreEqual(bad, Aside("damaged"));
            CollectionAssert.AreEqual(_two, Aside("unfinished"));
            Assert.IsTrue(File.Exists(At(old)), "that one has had its day, and goes with the others");
        }

        [Test]
        public void AHalfWrittenNewOneIsNotUsed([Values] bool thereIsALastOne, [ValueSource(nameof(SetClocks))] double ago)
        {
            string left = NewAfter(_one, null);
            Put(thereIsALastOne ? SaveFile.Name : SaveFile.BackupName, _one);
            Put(left, _two.Take(900).ToArray());
            WrittenAgo(left, ago);
            Assert.AreEqual(TimeOf(_one), Time(Look()));
            var file = LookWithAClock();
            file.Write(_two);
            _now = 61000;
            file.Write(_places);
            CollectionAssert.AreEqual(_places, Bytes(SaveFile.Name));
            Assert.AreEqual(2, Files().Length, string.Join(", ", Files()));
        }

        [Test]
        public void ANewOneSaysWhatItComesAfter()
        {
            Put(SaveFile.Name, _one);
            Put(SaveFile.BackupName, _places);
            Put(NewAfter(null, null, 4), _one.Take(100).ToArray());
            var file = Look();
            Assert.IsNull(file.NewName);
            file.Write(_two);
            string run = file.NewName.Split('.')[2];
            Assert.AreEqual(NewAfter(_one, _places, 5, run), file.NewName);
            StringAssert.IsMatch("^[0-9a-f]{12}$", run);
            Assert.AreNotEqual(run, Other());

            string Other()
            {
                var other = Look();
                other.Write(_one);
                return other.NewName.Split('.')[2];
            }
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
        public void ANewOneThatAnotherCopyIsPuttingInPlaceIsLeftToIt([Values] bool named, [Values(-3600, 3600)] double ago)
        {
            string theirs = named ? NewAfter(_one, null) : New;
            Put(SaveFile.BackupName, _one);
            Put(theirs, _two);
            WrittenAgo(theirs, ago);
            var other = System.Threading.Tasks.Task.Run(() =>
            {
                System.Threading.Thread.Sleep(200);
                File.Move(At(theirs), At(SaveFile.Name));
            });
            var file = Look();
            Assert.IsTrue(other.IsCompleted, "it did not wait");
            other.Wait(); // it would throw if its file had been taken from it
            Assert.AreEqual(SaveFound.Good, file.Found);
            Assert.AreEqual(TimeOf(_two), Time(file));
            file.Write(_places);
        }

        [Test]
        public void WhatKilledGamesLeftBehindGoesOnceItHasLainThereForAMinuteAndNothingElseDoes([ValueSource(nameof(SetClocks))] double ago)
        {
            Put(SaveFile.Name, _one);
            string[] left = Enumerable.Range(0, 5).Select(i => i == 0 ? New : NewAfter(_one, null, i)).ToArray();
            for (int i = 0; i < left.Length; i++)
            {
                Put(left[i], i % 2 == 0 ? _two : _two.Take(700).ToArray());
                WrittenAgo(left[i], ago);
            }
            string kept = "game 2026-12-16 14-05-33 damaged.save", later = NewAfter(_one, null, 9);
            Put(kept, _two);
            WrittenAgo(kept, 3600);
            Put(later, FromLater(_two));
            var file = LookWithAClock();
            Assert.AreEqual(8, Files().Length, "looking removes nothing");
            file.Write(_places);
            _now += 59000;
            file.Write(_one);
            Assert.AreEqual(9, Files().Length, "that was no minute");
            // Another copy starts on one now, and goes on with another.
            string fresh = NewAfter(_places, _one, 20);
            Put(fresh, _two.Take(700).ToArray());
            WrittenAgo(fresh, ago);
            Put(left[1], _two.Take(800).ToArray());
            WrittenAgo(left[1], ago);
            _now += 2000;
            file.Write(_places);
            CollectionAssert.AreEquivalent(new[] { SaveFile.Name, SaveFile.BackupName, kept, later, fresh, left[1] }, Files());
            _now += 61000;
            file.Write(_one);
            CollectionAssert.AreEquivalent(new[] { SaveFile.Name, SaveFile.BackupName, kept, later }, Files(), "only what a later version has written is left");
        }

        [Test]
        public void ARunThatHasJustStartedRemovesNothing([ValueSource(nameof(SetClocks))] double ago)
        {
            Put(SaveFile.Name, _one);
            Put(New, _two);
            WrittenAgo(New, ago);
            for (int run = 0; run < 3; run++)
            {
                var file = Look();
                file.Write(run % 2 == 0 ? _two : _one);
                file.Write(_places);
            }
            CollectionAssert.AreEqual(_two, Bytes(New));
        }

        [Test]
        public void WhenItCannotBeWrittenTheOldOneStays()
        {
            Put(SaveFile.Name, _one);
            var file = Look();
            CannotWrite(file);
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.Name));
            file.Write(_two);
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.BackupName));
        }

        [Test]
        public void ABrokenSaveStaysWhereItIsWhenItsReplacementCannotBeWritten()
        {
            Put(SaveFile.Name, Broken(_one));
            var file = Look();
            CannotWrite(file);
            CollectionAssert.AreEqual(new[] { SaveFile.Name }, Files());
        }

        // The folder can be read, and nothing can be put in it.
        void CannotWrite(SaveFile file)
        {
            Mode("500");
            try
            {
                if (CanStillBeWritten())
                    Assert.Ignore("nothing is locked for this user");
                for (int i = 0; i < 2; i++)
                    Assert.IsNotInstanceOf<SaveTakenException>(Assert.Catch<Exception>(() => file.Write(_two)));
            }
            finally
            {
                Mode("700");
            }
        }

        bool CanStillBeWritten()
        {
            try
            {
                File.WriteAllBytes(At("try"), new byte[1]);
                File.Delete(At("try"));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        [Test]
        public void ASwapThatKeepsFailingLeavesOneNewOneAndNotOneForEachTry()
        {
            Put(SaveFile.Name, _one);
            var file = Look();
            Directory.CreateDirectory(At(SaveFile.BackupName + "/in the way"));
            for (int i = 0; i < 4; i++)
                Assert.Catch<Exception>(() => file.Write(i % 2 == 0 ? _two : _places));
            CollectionAssert.AreEqual(_places, Bytes(Files().Single(n => n.StartsWith("game.new"))));
        }

        [Test]
        public void TheTitleSaysWhereTheGameWasLeft()
        {
            foreach (var (place, words) in new[] { ("studio", "the Studio"), ("velvet", "Velvet"), ("arcade", "the Arcade"), ("pool", "the Pool"), ("story_room", "the Story room"), ("office", "the Office") })
                Assert.AreEqual("Day 1, 08:00, " + words, SaveLines.Left(SavedGame.Read(SaveStage.Save(place, SaveStage.Open(place, 1)))));
        }
    }
}
