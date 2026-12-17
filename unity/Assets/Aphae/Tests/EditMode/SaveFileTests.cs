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
            Put(SaveFile.NewName, _two);
            var file = Look();
            Assert.AreEqual(SaveFound.Good, file.Found);
            Assert.AreEqual(TimeOf(_two), Time(file));
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
        }

        [Test]
        public void AHalfWrittenNewOneIsNotUsed()
        {
            Put(SaveFile.Name, _one);
            Put(SaveFile.NewName, _two.Take(900).ToArray());
            Assert.AreEqual(TimeOf(_one), Time(Look()));
            var file = Look();
            file.Write(_two);
            CollectionAssert.AreEqual(_two, Bytes(SaveFile.Name));
            Assert.AreEqual(2, Files().Length);
        }

        [Test]
        public void WhenItCannotBeWrittenTheOldOneStays()
        {
            Put(SaveFile.Name, _one);
            var file = Look();
            Directory.CreateDirectory(At(SaveFile.NewName)); // something is in the way
            Assert.Catch<Exception>(() => file.Write(_two));
            CollectionAssert.AreEqual(_one, Bytes(SaveFile.Name));
        }

        [Test]
        public void ABrokenSaveStaysWhereItIsWhenItsReplacementCannotBeWritten()
        {
            Put(SaveFile.Name, Broken(_one));
            var file = Look();
            Directory.CreateDirectory(At(SaveFile.NewName));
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
