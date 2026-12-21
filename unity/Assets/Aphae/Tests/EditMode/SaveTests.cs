using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>
    /// The rule: saving and loading changes nothing. A game that was saved,
    /// closed and loaded at any minute goes on exactly like one that never was.
    /// That is for equal steps, as these tests take them.
    /// </summary>
    public class SaveTests
    {
        // --- Nothing is forgotten ---

        [Test]
        public void EverythingInTheSimIsInTheSaveMap() => CollectionAssert.IsEmpty(SaveMap.Problems(),
            "Something in Core is new. Name it in Core/Save/SaveMap.cs: saved, or left out and why. See \"Saves\" in unity/README.md.\n" + string.Join("\n", SaveMap.Problems()));

        [Test]
        public void TheMovedCardIsSavedButItsListenerIsNot()
        {
            const string place = "story_room";
            var sim = SetStage.Quiet(place);
            Card moved = null;
            void OnPlaced(AgentSim who, Card card, bool pin)
            {
                if (!pin && card.MovedBy == who.Id)
                    moved = card;
            }

            sim.Activities.CardPlaced += OnPlaced;
            for (int visit = 0; visit < 30 && moved == null; visit++)
            {
                SetStage.Use(sim, sim.Agents[0], "wall_left");
                for (int frame = 0; frame < 9 * SetStage.Minute && moved == null; frame++)
                    sim.Tick(SetStage.Frame);
            }
            Assert.IsNotNull(moved, "somebody moved a card");
            Assert.AreNotEqual(moved.Home, moved.Place);

            var save = SaveStage.Save(place, sim);
            sim.Activities.CardPlaced -= OnPlaced;
            CollectionAssert.AreEqual(save, SaveStage.Save(place, sim));

            var loaded = SaveStage.Load(save).Sim.Activities.Cards.At(moved.Place);
            Assert.IsNotNull(loaded);
            Assert.AreEqual(moved.Number, loaded.Number);
            Assert.AreEqual(moved.Owner, loaded.Owner);
            Assert.AreEqual(moved.Home, loaded.Home);
            Assert.AreEqual(moved.MovedBy, loaded.MovedBy);
        }

        // --- It goes on as if nothing had happened ---

        [Test]
        public void ADayLoadedEveryMinuteIsTheSameDay([ValueSource(typeof(SaveStage), nameof(SaveStage.Places))] string place) =>
            SaveStage.RelayFreePlay(place, 1, SaveStage.FramesPerDay, 60);

        static readonly EpisodeChoice[] Choices = { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn };

        [TestCase("studio", EpisodeChoice.Warn, true)]
        [TestCase("velvet", EpisodeChoice.Air, false)]
        [TestCase("arcade", EpisodeChoice.Bury, false)]
        [TestCase("pool", EpisodeChoice.Warn, false)]
        [TestCase("story_room", EpisodeChoice.Bury, true)]
        public void AnEpisodeLoadedEveryMinuteIsTheSameEpisode(string set, EpisodeChoice choice, bool leaky) =>
            RelayEpisode(set, Array.IndexOf(SaveStage.Sets, set) + 1, choice, leaky);

        static void RelayEpisode(string set, int seed, EpisodeChoice choice, bool leaky = false)
        {
            SavedEpisode whole = new SavedEpisode(set, seed, choice, leaky), relay = new SavedEpisode(set, seed, choice, leaky);
            var savedAt = new HashSet<string>();
            for (int minute = 0, loads = 0; !whole.IsOver;)
            {
                whole.Next();
                relay.Next();
                if (relay.Episode.Card == null && (int)relay.Sim.Clock.GameMinutes == minute)
                    continue;
                minute = (int)relay.Sim.Clock.GameMinutes;
                savedAt.Add(relay.Moment);
                relay.Reload();
                if (relay.Episode.Card != null && relay.Episode.Phase != EpisodePhase.Night || ++loads % 60 == 0)
                    Compare(whole, relay);
            }
            Compare(whole, relay);
            foreach (var moment in new[] { "Intro", "Morning", "Midday", "Choice", "Exchange", "Evening", "Wrap", "Cut", "Grades", "Night", "Over" })
                CollectionAssert.Contains(savedAt, moment, $"{set}, seed {seed}, {choice}");
        }

        static void Compare(SavedEpisode whole, SavedEpisode relay)
        {
            string where = $"{whole.Set}, {whole.Moment}, {whole.Sim.Clock.TimeString} on day {whole.Sim.Clock.Day}";
            if (whole.Episode.IsRunning)
                StateOf.AreSame(whole.Episode, relay.Episode, where);
            else
                StateOf.AreSame(whole.Sim, relay.Sim, where);
        }

        [Test, Explicit("The long one: run it by name before a pull request. APHAE_SAVE_SEEDS says how many seeds, 20 if it does not.")]
        public void EveryMinuteOverManySeeds()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("APHAE_SAVE_SEEDS"), out int n) ? n : 20, loads = 0;
            foreach (string place in SaveStage.Places)
            {
                for (int seed = 1; seed <= seeds; seed++)
                    SaveStage.RelayFreePlay(place, 100 + seed, SaveStage.FramesPerDay * (seed % 10 == 0 ? 7 : 1), 60);
                loads += 1440 * seeds;
                Console.WriteLine($"SAVES {place}: {seeds} seeds, every minute, the same");
            }
            foreach (string set in SaveStage.Sets)
            {
                for (int seed = 1; seed <= seeds; seed++)
                    foreach (var choice in Choices)
                        RelayEpisode(set, 100 + seed, choice, leaky: seed % 4 == 0);
                Console.WriteLine($"SAVES episode in {set}: {seeds} seeds, {Choices.Length} choices, every minute and every card, the same");
            }
        }

        [Test]
        public void SavingAloneChangesNothing()
        {
            foreach (string place in new[] { "story_room", "pool" })
            {
                Simulation whole = SaveStage.Open(place, 7), saved = SaveStage.Open(place, 7);
                for (int frame = 0; frame < SaveStage.FramesPerDay / 2; frame++)
                {
                    SaveStage.Play(whole, frame);
                    SaveStage.Play(saved, frame);
                    if (frame % 60 == 0)
                        SaveStage.Save(place, saved);
                }
                StateOf.AreSame(whole, saved, place);
            }
            SavedEpisode plain = new SavedEpisode("studio", 7, EpisodeChoice.Warn), other = new SavedEpisode("studio", 7, EpisodeChoice.Warn);
            for (int step = 0; plain.Episode.IsRunning; step++)
            {
                plain.Next();
                other.Next();
                if (step % 128 == 0 || other.Episode.Card != null)
                    SaveStage.Save("studio", other.Sim, other.Episode);
            }
            Compare(plain, other);
        }

        [Test]
        public void TheSameSaveCanBeLoadedTwice()
        {
            foreach (string place in new[] { "studio", "arcade", "story_room" })
            {
                var sim = SaveStage.Open(place, 11);
                int frame = 0;
                for (; frame < 30000; frame++)
                    SaveStage.Play(sim, frame);
                byte[] save = SaveStage.Save(place, sim), copy = (byte[])save.Clone();
                Simulation first = SaveStage.Load(save).Sim;
                for (int i = 0; i < 30000; i++)
                    SaveStage.Play(first, frame + i);
                CollectionAssert.AreEqual(copy, save);
                Simulation second = SaveStage.Load(save).Sim;
                StateOf.AreSame(sim, second, place);
                for (int i = 0; i < 30000; i++)
                {
                    SaveStage.Play(sim, frame + i);
                    SaveStage.Play(second, frame + i);
                }
                StateOf.AreSame(sim, first, place + ", the first");
                StateOf.AreSame(sim, second, place + ", the second");
                CollectionAssert.AreEqual(SaveStage.Save(place, first), SaveStage.Save(place, second), "the same game, the same bytes");
            }
        }

        [Test]
        public void EveryPlaceComesBackAsItWasLeft()
        {
            var sims = SaveStage.Places.ToDictionary(id => id, id => SaveStage.Open(id, 5));
            int frames = 6000;
            foreach (var place in sims)
                for (int frame = 0; frame < (frames += 3000); frame++)
                    SaveStage.Play(place.Value, frame);
            var game = SavedGame.Read(SavedGame.Write("pool", 99, sims.Select(s => new SavedGame.PlayedPlace(s.Key, s.Value)).ToList()));
            Assert.AreEqual("pool", game.Place);
            Assert.AreEqual("pool", game.Places[0].Id);
            Assert.AreEqual(99, game.RunSeed);
            Assert.IsNull(game.Episode);
            CollectionAssert.IsEmpty(game.StartFresh);
            CollectionAssert.AreEquivalent(SaveStage.Places, game.Places.Select(p => p.Id));
            foreach (var place in game.Places)
                StateOf.AreSame(sims[place.Id], place.Sim, place.Id);
        }

        [Test]
        public void TheTitleCanSayWhereItWas()
        {
            var episode = new SavedEpisode("studio", 3, EpisodeChoice.Bury);
            while (episode.Moment != "Choice")
                episode.Next();
            var info = SavedGame.Peek(SaveStage.Save("studio", episode.Sim, episode.Episode));
            Assert.AreEqual("studio", info.Place);
            Assert.AreEqual(1, info.Day);
            Assert.AreEqual(episode.Sim.Clock.TimeString, info.Time);
            Assert.IsTrue(info.HasEpisode);
        }

        [Test]
        public void NothingIsSavedInTheMiddleOfAStep()
        {
            var sim = SaveStage.Open("studio", 1);
            var places = new[] { new SavedGame.PlayedPlace("studio", sim) };
            int asked = 0;
            sim.Conversations.LineSpoken += (_, __, ___, ____, _____, ______) =>
            {
                asked++;
                Assert.IsFalse(SavedGame.MayWrite(places));
                Assert.Throws<InvalidOperationException>(() => SavedGame.Write("studio", 1, places));
            };
            for (int frame = 0; frame < 7200; frame++)
                sim.Tick(SaveStage.Frame);
            Assert.Greater(asked, 0);
            Assert.IsTrue(SavedGame.MayWrite(places));
            Assert.DoesNotThrow(() => SavedGame.Write("studio", 1, places));
        }

        [Test]
        public void NothingPersonalIsInIt()
        {
            var episode = new SavedEpisode("velvet", 4, EpisodeChoice.Air);
            while (episode.Moment != "Grades")
                episode.Next();
            byte[] save = SaveStage.Save("velvet", episode.Sim, episode.Episode);
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (string word in new[] { Environment.UserName, Environment.MachineName, home, Path.GetFileName(home), Directory.GetCurrentDirectory(), "/Users/", "/home/", "\\Users\\", "Assets/" })
                foreach (var encoding in new[] { Encoding.UTF8, Encoding.Unicode })
                    if (!string.IsNullOrEmpty(word))
                        Assert.Less(IndexOf(save, encoding.GetBytes(word)), 0, $"there is a \"{word}\" in the save");
        }

        static int IndexOf(byte[] bytes, byte[] part)
        {
            for (int i = 0; i + part.Length <= bytes.Length; i++)
            {
                int same = 0;
                while (same < part.Length && bytes[i + same] == part[same])
                    same++;
                if (same == part.Length)
                    return i;
            }
            return -1;
        }

        // --- A save that is not right ---

        static byte[] _twoPlaces;

        // The player is in the Studio, in an episode, and has been to the Arcade.
        static byte[] TwoPlaces()
        {
            if (_twoPlaces != null)
                return (byte[])_twoPlaces.Clone();
            var episode = new SavedEpisode("studio", 6, EpisodeChoice.Bury);
            while (episode.Moment != "Wrap")
                episode.Next();
            var arcade = SaveStage.Open("arcade", 6);
            for (int frame = 0; frame < 20000; frame++)
                SaveStage.Play(arcade, frame);
            _twoPlaces = SavedGame.Write("studio", 6, new[] { new SavedGame.PlayedPlace("arcade", arcade), new SavedGame.PlayedPlace("studio", episode.Sim) }, episode.Episode);
            return (byte[])_twoPlaces.Clone();
        }

        static SaveProblem ProblemWith(byte[] save) => Assert.Throws<SaveException>(() => SavedGame.Read(save)).Problem;

        // Where each block starts and how long it is, past its length and its hash.
        static List<(int at, int count)> Blocks(byte[] save)
        {
            var blocks = new List<(int, int)>();
            for (int at = 16; at < save.Length;)
            {
                int count = BitConverter.ToInt32(save, at);
                blocks.Add((at + 36, count));
                at += 36 + count;
            }
            return blocks;
        }

        static void Seal(byte[] save, (int at, int count) block)
        {
            using (var sha = SHA256.Create())
                Array.Copy(sha.ComputeHash(save, block.at, block.count), 0, save, block.at - 32, 32);
        }

        static void SealFront(byte[] save)
        {
            using (var sha = SHA256.Create())
                Array.Copy(sha.ComputeHash(save, 0, 12), 0, save, 12, 4);
        }

        [Test]
        public void WhatIsNoSaveIsDamaged()
        {
            Assert.AreEqual(SaveProblem.Damaged, ProblemWith(null));
            Assert.AreEqual(SaveProblem.Damaged, ProblemWith(new byte[0]));
            Assert.AreEqual(SaveProblem.Damaged, ProblemWith(new byte[5000]));
            Assert.AreEqual(SaveProblem.Damaged, ProblemWith(Encoding.UTF8.GetBytes("{\"save\": \"this is a file of another kind altogether\"}")));
            byte[] noise = new byte[5000];
            new System.Random(1).NextBytes(noise);
            Assert.AreEqual(SaveProblem.Damaged, ProblemWith(noise));
        }

        [Test]
        public void HalfASaveIsDamagedWhereverItStops()
        {
            byte[] whole = TwoPlaces();
            var arcade = Blocks(whole)[2];
            for (int length = 0; length < whole.Length; length += length < 400 ? 7 : 997)
            {
                byte[] cut = whole.Take(length).ToArray(), emptied = cut.Concat(new byte[whole.Length - length]).ToArray(); // as a file that was never finished, and as one with nothing in the rest of it
                if (length < arcade.at - 36)
                {
                    Assert.AreEqual(SaveProblem.Damaged, ProblemWith(cut), $"cut off at {length}");
                    Assert.AreEqual(SaveProblem.Damaged, ProblemWith(emptied), $"empty from {length}");
                }
                else
                {
                    CollectionAssert.AreEqual(new[] { "arcade" }, SavedGame.Read(cut).StartFresh, $"cut off at {length}");
                    if (length < arcade.at - 32)
                        Assert.AreEqual(SaveProblem.Damaged, ProblemWith(emptied), $"empty from {length}: a length of less than there is");
                    else
                        CollectionAssert.AreEqual(new[] { "arcade" }, SavedGame.Read(emptied).StartFresh, $"empty from {length}");
                }
            }
        }

        [Test]
        public void OneWrongByteIsFound()
        {
            byte[] whole = TwoPlaces();
            var arcade = Blocks(whole)[2];
            var random = new System.Random(2);
            for (int i = 0; i < 150; i++)
            {
                int at = i < 60 ? i : random.Next(whole.Length);
                byte[] save = (byte[])whole.Clone();
                save[at] ^= (byte)(1 << random.Next(8));
                // A shorter length leaves something after the last place. A longer one is more than there is.
                bool shorter = at >= arcade.at - 36 && at < arcade.at - 32 && save[at] < whole[at];
                if (at < arcade.at - 36 || shorter)
                    Assert.AreEqual(SaveProblem.Damaged, ProblemWith(save), $"byte {at}");
                else
                    CollectionAssert.AreEqual(new[] { "arcade" }, SavedGame.Read(save).StartFresh, $"byte {at}");
            }
        }

        // With every check right, so that only what is too much is wrong.
        [Test]
        public void MoreThanThereShouldBeIsDamaged([Values(1, 40)] int more)
        {
            byte[] good = TwoPlaces();
            var front = Blocks(good)[0];
            byte[] inFront = good.Take(front.at + front.count).Concat(new byte[more]).Concat(good.Skip(front.at + front.count)).ToArray();
            BitConverter.GetBytes(front.count + more).CopyTo(inFront, front.at - 36);
            Seal(inFront, (front.at, front.count + more));
            byte[] atTheEnd = good.Concat(new byte[more]).ToArray();

            Assert.AreEqual(2, SavedGame.Read(good).Places.Count);
            Assert.AreEqual(SaveProblem.Damaged, ProblemWith(inFront));
            Assert.AreEqual(SaveProblem.Damaged, Assert.Throws<SaveException>(() => SavedGame.Peek(inFront)).Problem);
            Assert.AreEqual(SaveProblem.Damaged, ProblemWith(atTheEnd));

            // And when the last place cannot be read: it is damaged, or somebody in it is gone.
            byte[] badPlace = (byte[])atTheEnd.Clone();
            badPlace[Blocks(good)[2].at + 300] ^= 4;
            Assert.AreEqual(SaveProblem.Damaged, ProblemWith(badPlace));
            Assert.AreEqual(SaveProblem.Damaged, Assert.Throws<SaveException>(() => SavedGame.Read(atTheEnd, With("arcade", NobodyCalledBob))).Problem);
        }

        [Test]
        public void ADamagedPlaceCostsThatPlaceOnly()
        {
            byte[] whole = TwoPlaces(), save = TwoPlaces();
            save[Blocks(save)[2].at + 300] ^= 4;
            SavedGame game = SavedGame.Read(save), good = SavedGame.Read(whole);
            CollectionAssert.AreEqual(new[] { "arcade" }, game.StartFresh);
            CollectionAssert.AreEqual(new[] { "arcade" }, game.DamagedPlaces);
            CollectionAssert.AreEqual(new[] { "studio" }, game.Places.Select(p => p.Id));
            StateOf.AreSame(good.Episode, game.Episode, "the place they are in");
        }

        // Somebody has been at it, and made the hashes fit again. Then anything may be in there.
        [Test]
        public void ASaveWithAnythingInItIsReadOrRefusedAndNothingElse()
        {
            byte[] whole = TwoPlaces();
            var random = new System.Random(3);
            int refused = 0, read = 0;
            for (int i = 0; i < 500; i++)
            {
                byte[] save = (byte[])whole.Clone();
                var block = Blocks(whole)[i % 10 == 0 ? 0 : 1];
                for (int n = random.Next(3); n >= 0; n--)
                    save[block.at + random.Next(i % 2 == 0 ? Math.Min(block.count, 6000) : block.count)] = (byte)random.Next(256);
                Seal(save, block);
                try
                {
                    SavedGame.Read(save);
                    read++;
                }
                catch (SaveException)
                {
                    refused++;
                }
            }
            Assert.Greater(refused, 100);
            Assert.Greater(read, 5, "some only change a word or a number");
        }

        [Test]
        public void HugeCountsAskForNoMemory()
        {
            byte[] save = TwoPlaces();
            var block = Blocks(save)[1];
            for (int at = block.at; at < block.at + 400; at++)
            {
                byte[] bad = (byte[])save.Clone();
                bad[at] = bad[at + 1] = bad[at + 2] = 0xff;
                Seal(bad, block);
                long before = GC.GetTotalMemory(false);
                try { SavedGame.Read(bad); } catch (SaveException) { }
                Assert.Less(GC.GetTotalMemory(false) - before, 100_000_000, $"byte {at}");
            }
        }

        // --- Other versions ---

        [Test]
        public void ASaveFromALaterVersionSaysSo()
        {
            byte[] save = TwoPlaces();
            save[8] = (byte)(SavedGame.Format + 1);
            SealFront(save);
            for (int i = 16; i < save.Length; i++)
                save[i] ^= 0x55; // whatever it has made of the rest
            Assert.AreEqual(SaveProblem.Newer, ProblemWith(save));
            Assert.AreEqual(SaveProblem.Newer, Assert.Throws<SaveException>(() => SavedGame.Peek(save)).Problem);
        }

        static Func<string, PlayableSetDefinition> With(string id, Action<PlayableSetDefinition> change) => asked =>
        {
            var set = PlayableSetDefinition.Load(asked);
            if (asked != id)
                return set;
            change(set);
            return change == Gone ? null : set;
        };

        static void Gone(PlayableSetDefinition set) { }
        static void NobodyCalledBob(PlayableSetDefinition set) => set.spawns = set.spawns.Where(s => s.id != "bob").ToArray();
        static void SomebodyNew(PlayableSetDefinition set) => set.spawns = set.spawns.Append(new SetSpawnPoint { id = "zoe", displayName = "Zoe", col = set.spawns[0].col, row = set.spawns[0].row }).ToArray();
        static void OneThingLess(PlayableSetDefinition set) => set.stations = set.stations.Where(s => s.id != set.stations[0].id).ToArray();

        [Test]
        public void SomebodyOrSomethingThatIsGoneMakesItAnOlderSave()
        {
            byte[] save = TwoPlaces();
            foreach (var change in new Action<PlayableSetDefinition>[] { Gone, NobodyCalledBob, SomebodyNew, OneThingLess })
            {
                Assert.AreEqual(SaveProblem.Older, Assert.Throws<SaveException>(() => SavedGame.Read(save, With("studio", change))).Problem, change.Method.Name);
                var game = SavedGame.Read(save, With("arcade", change));
                CollectionAssert.AreEqual(new[] { "arcade" }, game.StartFresh, change.Method.Name);
                CollectionAssert.IsEmpty(game.DamagedPlaces, change.Method.Name);
                Assert.AreEqual("studio", game.Place);
                Assert.IsNotNull(game.Episode);
            }
        }

        [Test]
        public void ARearrangedRoomIsGoneOnIn([ValueSource(typeof(SaveStage), nameof(SaveStage.Sets))] string place)
        {
            var sim = SaveStage.Open(place, 8);
            int frame = 0;
            for (int hour = 1; hour <= 6; hour++)
            {
                for (; frame < hour * 5000; frame++)
                    SaveStage.Play(sim, frame);
                // Two things have changed over: their seats, and what is in the way.
                var game = SavedGame.Read(SaveStage.Save(place, sim), With(place, set =>
                {
                    var a = set.stations[0];
                    var b = set.stations[1];
                    (a.useWorldX, b.useWorldX) = (b.useWorldX, a.useWorldX);
                    (a.useWorldZ, b.useWorldZ) = (b.useWorldZ, a.useWorldZ);
                    (a.approachCol, b.approachCol) = (b.approachCol, a.approachCol);
                    (a.approachRow, b.approachRow) = (b.approachRow, a.approachRow);
                    (a.way, b.way) = (b.way, a.way);
                    (a.wayThrough, b.wayThrough) = (b.wayThrough, a.wayThrough);
                }));
                var loaded = game.Sim;
                SaveStage.Listen(loaded);
                foreach (var agent in loaded.Agents)
                    Assert.IsTrue(loaded.Nav.IsWalkable(agent.Position), $"{agent.Id} at {frame}");
                int thoughts = loaded.ThinkCount;
                for (int i = 0; i < 40000; i++)
                    SaveStage.Play(loaded, frame + i);
                Assert.Greater(loaded.ThinkCount, thoughts);
                foreach (var obj in loaded.Office.Objects)
                    foreach (var agent in loaded.Agents)
                        if (obj.IsOccupiedBy(agent) && agent.State == AgentState.Idle && !agent.OffTheFloor)
                            Assert.IsTrue(loaded.Producer.WaitingCount > 0, $"{agent.Id} still has {obj.Id}");
            }
        }

        // The save code is not public, so the test goes round by the back.
        static object Saved(string type)
        {
            var of = typeof(SaveMap).GetMethod("Of", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(string) }, null);
            return of.Invoke(null, new object[] { type });
        }

        static T Field<T>(object of, string name) => (T)of.GetType().GetField(name).GetValue(of);

        [Test]
        public void AFieldAddedLaterIsMissedUnlessTheMapSaysSo()
        {
            var sim = SaveStage.Open("studio", 2);
            for (int frame = 0; frame < 20000; frame++)
                SaveStage.Play(sim, frame);
            Assert.Greater(sim.Conversations.CompletedCount, 0);
            object talks = Saved("talks");
            var fields = Field<System.Collections.IList>(talks, "Saved");
            object added = fields[1];
            byte[] before;
            fields.RemoveAt(1);
            try { before = SaveStage.Save("studio", sim); }
            finally { fields.Insert(1, added); }

            Assert.AreEqual(SaveProblem.Older, ProblemWith(before));
            var newer = Field<HashSet<string>>(talks, "Newer");
            newer.Add("CompletedCount");
            try { Assert.AreEqual(0, SavedGame.Read(before).Sim.Conversations.CompletedCount); }
            finally { newer.Remove("CompletedCount"); }
        }

        [Test]
        public void AFieldThatIsGoneIsReadPastIfTheMapSaysSo()
        {
            var sim = SaveStage.Open("studio", 2);
            for (int frame = 0; frame < 20000; frame++)
                SaveStage.Play(sim, frame);
            byte[] before = SaveStage.Save("studio", sim);
            object person = Saved("person"), secrets = Saved("secrets");
            var cases = new[] { (person, "strolledAt"), (person, "path"), (secrets, "files") }; // a number, a list, and one full of other things
            foreach (var (type, name) in cases)
            {
                var fields = Field<System.Collections.IList>(type, "Saved");
                int at = Enumerable.Range(0, fields.Count).First(i => Field<string>(fields[i], "Name") == name);
                object field = fields[at];
                fields.RemoveAt(at);
                try
                {
                    Assert.AreEqual(SaveProblem.Older, ProblemWith(before), name);
                    var gone = Field<HashSet<string>>(type, "Gone");
                    gone.Add(name);
                    try { Assert.AreEqual(sim.Clock.GameMinutes, SavedGame.Read(before).Sim.Clock.GameMinutes, name); }
                    finally { gone.Remove(name); }
                }
                finally { fields.Insert(at, field); }
            }
        }

        // --- Saves that were written before ---

        static string SampleFolder([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here), "SampleSaves");

        static IEnumerable<string> Samples() => Directory.GetFiles(SampleFolder(), "*.save").Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal);

        /// <summary>Every sample there is goes on for a day: an episode to its end and its morning, and then free play in every place in it.</summary>
        [TestCaseSource(nameof(Samples))]
        public void ASaveFromAnEarlierVersionStillGoesOn(string sample)
        {
            var game = SaveStage.Load(File.ReadAllBytes(Path.Combine(SampleFolder(), sample)));
            CollectionAssert.IsEmpty(game.StartFresh);
            if (game.Episode != null)
            {
                var episode = game.Episode;
                for (int step = 0; episode.IsRunning && step < 400000; step++)
                    if (episode.Phase == EpisodePhase.Night)
                        episode.RunNight(1000);
                    else if (episode.Card == null)
                        episode.Step();
                    else if (episode.Card.Kind == EpisodeCardKind.Wrap)
                        episode.KeepWatching();
                    else
                        episode.Answer(0);
                Assert.IsFalse(episode.IsRunning);
            }
            foreach (var place in game.Places)
            {
                float from = place.Sim.Clock.GameMinutes;
                place.Sim.Clock.SetSpeed(1);
                for (int frame = 0; frame < SaveStage.FramesPerDay; frame++)
                    place.Sim.Tick(SaveStage.Frame);
                Assert.Greater(place.Sim.Clock.GameMinutes, from + 1400f, place.Id);
            }
        }

        [Test]
        public void ThereAreSamples() => CollectionAssert.IsNotEmpty(Samples());

        [Test, Explicit("Writes a sample save, for a release: see \"Saves\" in unity/README.md. APHAE_SAMPLE_NAME is what it is called.")]
        public void WriteASample()
        {
            string name = Environment.GetEnvironmentVariable("APHAE_SAMPLE_NAME");
            Assert.IsFalse(string.IsNullOrEmpty(name), "set APHAE_SAMPLE_NAME, to the version for example");
            string file = Path.Combine(SampleFolder(), name + ".save");
            Assert.IsFalse(File.Exists(file), "there is one of that name, and samples are never written again");
            // Every place, and an episode in the evening with everything under way.
            var episode = new SavedEpisode("studio", 12, EpisodeChoice.Warn);
            while (episode.Moment != "Evening" || episode.Sim.Clock.GameMinutes < 1110f)
                episode.Next();
            var places = new List<SavedGame.PlayedPlace> { new SavedGame.PlayedPlace("studio", episode.Sim) };
            foreach (string place in SaveStage.Places.Where(p => p != "studio"))
            {
                var sim = SaveStage.Open(place, 12);
                for (int frame = 0; frame < SaveStage.FramesPerDay * 2; frame++)
                    SaveStage.Play(sim, frame);
                places.Add(new SavedGame.PlayedPlace(place, sim));
            }
            Directory.CreateDirectory(SampleFolder());
            File.WriteAllBytes(file, SavedGame.Write("studio", 12, places, episode.Episode));
        }

        [Test, Explicit("Prints how big a save is and how long it takes. Run it by name.")]
        public void PrintSizesAndTimes()
        {
            foreach (string place in SaveStage.Places)
            {
                var sim = SaveStage.Open(place, 1);
                string line = "SIZE " + place;
                for (int frame = 0; frame < SaveStage.FramesPerDay * 30; frame++)
                {
                    SaveStage.Play(sim, frame);
                    int day = (frame + 1) / SaveStage.FramesPerDay;
                    if ((frame + 1) % SaveStage.FramesPerDay == 0 && (day == 1 || day == 7 || day == 30))
                        line += $", day {day}: {Time(() => SaveStage.Save(place, sim))}";
                }
                Console.WriteLine(line);
            }
            foreach (string set in SaveStage.Sets)
            {
                var episode = new SavedEpisode(set, 1, EpisodeChoice.Air);
                while (episode.Moment != "Night")
                    episode.Next();
                Console.WriteLine($"SIZE episode in {set}, at night: {Time(() => SaveStage.Save(set, episode.Sim, episode.Episode))}");
            }
        }

        static string Time(Func<byte[]> save)
        {
            byte[] bytes = save();
            double Best(Action what)
            {
                var times = new List<double>();
                for (int i = 0; i < 60; i++)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    what();
                    times.Add(watch.Elapsed.TotalMilliseconds);
                }
                times.Sort();
                return times[30];
            }
            return $"{bytes.Length / 1000.0:0} KB, write {Best(() => save()):0.0} ms, read {Best(() => SavedGame.Read(bytes)):0.0} ms";
        }
    }
}
