using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>Saving and going on in the real game. Every test has a folder of its own.</summary>
    [KeepsSavedSettings]
    public class SavePlayTests : EpisodeInPlay
    {
        static readonly string[] Places = { "studio", "velvet", "arcade", "pool", "story_room", "office" };

        string _folder;
        string[] _players;

        string At(string name) => Path.Combine(_folder, name);
        byte[] Main => File.ReadAllBytes(At(SaveFile.Name));
        SaveKeeper Saves => _root.Saves;
        Simulation Sim => _root.ActiveSim;

        // What is in the player's own folder: a test that changes any of it fails.
        static string[] Players() => !Directory.Exists(Application.persistentDataPath) ? new string[0] :
            Directory.GetFiles(Application.persistentDataPath, "game*").Select(f => $"{f} {new FileInfo(f).Length} {File.GetLastWriteTimeUtc(f):O}").OrderBy(f => f, StringComparer.Ordinal).ToArray();

        [SetUp]
        public void Folder()
        {
            _players = Players();
            _folder = Path.Combine(Application.temporaryCachePath, "save-tests", Guid.NewGuid().ToString("N"));
            SaveFolder.ForTests = _folder;
        }

        [TearDown]
        public void NobodysGameWasTouched()
        {
            SaveFolder.ForTests = "";
            SaveFolder.CheckForTests = null;
            CollectionAssert.AreEqual(_players, Players());
        }

        void Put(string name, byte[] bytes)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllBytes(At(name), bytes);
        }

        byte[] Now() => SavedGame.Write(_root.Sets.ActiveSetId, _root.RunSeed, _root.Sets.Visited(), _root.Episode.Episode);

        // Closed and started again: the title finds the file.
        IEnumerator StartAgain()
        {
            yield return Scene();
            Assert.AreEqual(_folder, Saves.File.Folder);
            yield return Drawn();
        }

        IEnumerator Continue()
        {
            var title = _root;
            yield return Drawn();
            Assert.IsNotNull(_root.Shell.ContinueButton, "no Continue on the title");
            Press(_root.Shell.ContinueButton);
            yield return NextScene(title);
            Assert.AreEqual(RunState.Playing, _root.Loop.State);
        }

        // A button takes no click before it has been drawn.
        static IEnumerator Drawn()
        {
            yield return null;
            yield return null;
        }

        // The game loads its scene again by itself, in the frame after it was told to.
        IEnumerator NextScene(GameRoot last)
        {
            DropKeyboard();
            for (int i = 0; i < 600 && (_root == null || _root == last); i++)
            {
                yield return null;
                _root = Object.FindObjectsByType<GameRoot>(FindObjectsSortMode.None).FirstOrDefault(r => r != last);
            }
            Assert.IsNotNull(_root, "no new scene");
            PutKeyboard();
        }

        // The title's game, going as free play, as if no save had been there.
        IEnumerator FreePlay(string place = "studio")
        {
            _root.Loop.StartRun();
            _root.Sets.Activate(place);
            for (int i = 0; i < 1500; i++)
                Sim.Tick(1f / 60f);
            yield return null;
        }

        static string Title(GameRoot root) => string.Join("|", root.Shell.GetComponentsInChildren<TMP_Text>().Select(t => Regex.Replace(t.text, "<[^>]+>", "")));

        [UnityTest, Timeout(120000)]
        public IEnumerator WeekContinuesFromThePreFeaturePlayer()
        {
            yield return StartAgain();
            Assert.IsNull(Saves.Game, "a fresh launch");
            Assert.IsNull(_root.Shell.ContinueButton);
            string path = Path.Combine(Application.dataPath, "Aphae/Tests/EditMode/SampleSaves/pre-week-dc021ed.save");
            Put(SaveFile.Name, File.ReadAllBytes(path));
            yield return StartAgain();
            Assert.AreEqual(6, Saves.Game.Places.Count);
            yield return Continue();
            Assert.IsEmpty(Episode.Week);
            Assert.AreEqual("studio", Sim.SetId);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            Episode.StartCut();
            foreach (var clip in Episode.Cut.footage.Take(3)) Episode.PickMoment(clip.id);
            yield return Drawn();
            yield return Ready();
            Press(Cards.Buttons[0]);
            Assert.AreEqual(EpisodePhase.Night, Episode.Phase);
            while (Episode.Phase == EpisodePhase.Night) yield return null;
            yield return SaveAndGoOn(EpisodeCardKind.LastTime);
            Assert.AreEqual(1, Episode.Week.Count);
            Assert.IsNotNull(Episode.Reply().beat);
            Episode.ShowWeek();
            yield return SaveAndGoOn(EpisodeCardKind.Week);
            Assert.AreEqual(1, Episode.Week.Count);
        }

        // --- Going on ---

        [UnityTest, Timeout(120000)]
        public IEnumerator ItGoesOnInEveryPlaceExactlyWhereItWas([ValueSource(nameof(Places))] string place)
        {
            yield return StartAgain();
            yield return FreePlay(place);
            Sim.Clock.SetSpeed(0); // it stands still, so that what is loaded can be compared
            Saves.SaveNow();
            byte[] left = Now();
            CollectionAssert.AreEqual(left, Main);
            var people = _root.AgentViews.ToDictionary(v => v.Agent.Id, v => v.Agent.Position);
            string where = SaveLines.Left(SavedGame.Read(left));

            yield return StartAgain();
            StringAssert.Contains(where, Title(_root));
            yield return Continue();
            Assert.AreEqual(place, _root.Sets.ActiveSetId);
            if (place == PlayableSetController.PoolSetId)
                Assert.IsNotNull(_root.Labels.transform.Find("Name Plate"), "Continue lost the Pool name backing");
            Assert.IsTrue(left.SequenceEqual(Now()), "it is not the game that was left");
            Assert.AreEqual(people.Count, _root.AgentViews.Count);
            foreach (var view in _root.AgentViews)
                Assert.AreEqual(people[view.Agent.Id], view.Agent.Position);
            Sim.Clock.SetSpeed(1);
            float from = Sim.Clock.GameMinutes;
            yield return new WaitForSecondsRealtime(1f);
            Assert.Greater(Sim.Clock.GameMinutes, from);
            Assert.IsFalse(Saves.Broken);
        }

        // What is on screen has to listen before the first step, or a line is not drawn and the day becomes another one.
        [UnityTest, Timeout(180000)]
        public IEnumerator OnScreenItGoesOnLikeOneThatWasNeverSaved([Values("story_room", "studio")] string place)
        {
            yield return StartAgain();
            yield return FreePlay(place);
            Sim.Clock.SetSpeed(0);
            Saves.SaveNow();
            byte[] left = Main;
            yield return StartAgain();
            yield return Continue();

            var twin = SavedGame.Read(left).Sim;
            twin.Secrets.BoothLine += (_, __, ___) => { };
            twin.Secrets.Whispered += (_, __, ___) => { };
            if (twin.Activities != null) // only the Story room has them
                twin.Activities.Remarked += (_, __, ___) => { };
            float step = 1f / 60f;
            Time.captureDeltaTime = step;
            yield return null;
            yield return null;
            Sim.Clock.SetSpeed(3);
            twin.Clock.SetSpeed(3);
            for (int i = 0; i < 6000; i++)
                yield return null;
            Sim.Clock.SetSpeed(0);
            // The twin takes the steps that the game took, until it is at the same minute.
            for (int i = 0; twin.Clock.GameMinutes < Sim.Clock.GameMinutes; i++)
            {
                Assert.Less(i, 10000);
                twin.Tick(Time.deltaTime);
            }
            Assert.AreEqual(Sim.Clock.GameMinutes, twin.Clock.GameMinutes);
            twin.Clock.SetSpeed(0);
            byte[] expected = SavedGame.Write(place, _root.RunSeed, new[] { new SavedGame.PlayedPlace(place, twin) });
            byte[] actual = SavedGame.Write(place, _root.RunSeed, new[] { new SavedGame.PlayedPlace(place, Sim) });
            Assert.IsTrue(expected.SequenceEqual(actual), "it became another day");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ContinueAndPlayAgainKeepTheVenue([Values("velvet", "arcade", "pool", "story_room")] string place)
        {
            yield return StartAgain();
            _root.Episode.Begin(place);
            yield return Ready();
            Episode.SkipOpening();
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice);
            yield return SaveAndGoOn(EpisodeCardKind.Choice);
            Assert.AreEqual(place, _root.Sets.ActiveSetId);
            Assert.AreSame(Sim, Episode.Sim);
            Assert.AreEqual(place, Episode.Data.set);
            Episode.Answer(1);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            Episode.StartCut();
            yield return SaveAndGoOn(EpisodeCardKind.Cut);
            Episode.LeaveCut();
            yield return Ready();
            var last = _root;
            Press(Cards.Buttons[1]);
            yield return NextScene(last);
            Assert.AreEqual(place, _root.Sets.ActiveSetId);
            Assert.AreEqual(place, Episode.Data.set);
            Assert.AreEqual(EpisodeCardKind.Title, Cards.Shown.Kind);
            Assert.IsNull(Episode.Cut);
            Assert.IsNull(Episode.Starred);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AnEpisodeGoesOnAtEveryCard()
        {
            yield return StartAgain();
            Press(_root.Shell.EpisodeButton);
            yield return Ready();
            foreach (var kind in new[] { EpisodeCardKind.Intro, EpisodeCardKind.Choice, EpisodeCardKind.Exchange, EpisodeCardKind.Wrap })
            {
                RunTo(() => Episode.Card?.Kind == kind);
                yield return SaveAndGoOn(kind);
            }
            Episode.StartCut();
            Episode.PickMoment(Episode.Card.Moments[1].Id);
            yield return SaveAndGoOn(EpisodeCardKind.Cut);
            Assert.AreEqual(1, Episode.Cut.picks.Count(id => id >= 0), "the half made cut");
            Episode.PickMoment(Episode.Card.Moments[0].Id);
            Episode.PickMoment(Episode.Card.Moments[2].Id);
            Episode.ShowCut();
            string letters = string.Join("", Episode.Card.Audiences.Select(a => a.Letter));
            yield return SaveAndGoOn(EpisodeCardKind.Grades);
            Assert.AreEqual(letters, string.Join("", Episode.Card.Audiences.Select(a => a.Letter)));

            // And in the middle of the night, which then goes on to the morning.
            yield return Ready();
            Press(Cards.Buttons[2]);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(EpisodePhase.Night, Episode.Phase);
            Saves.SaveNow();
            float at = SavedGame.Read(Main).Sim.Clock.GameMinutes;
            yield return StartAgain();
            yield return Continue();
            Assert.AreEqual(EpisodePhase.Night, Episode.Phase);
            Assert.GreaterOrEqual(Sim.Clock.GameMinutes, at);
            Assert.IsTrue(_root.Hushed, "the night can be heard");
            float until = Time.realtimeSinceStartup + 60f;
            while (_root.Episode.Running && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.IsFalse(_root.Episode.Running);
            Assert.IsFalse(_root.Hushed);
            Assert.AreEqual(2, Sim.Clock.Day);
            yield return null;
            Saves.SaveNow();
            Assert.IsNull(SavedGame.Read(Main).Episode, "the morning after is free play");
        }

        IEnumerator SaveAndGoOn(EpisodeCardKind kind)
        {
            yield return null;
            Assert.AreEqual(kind, Episode.Card.Kind);
            Saves.SaveNow();
            byte[] left = Now();
            CollectionAssert.AreEqual(left, Main, kind.ToString());
            yield return StartAgain();
            yield return Continue();
            Assert.IsTrue(left.SequenceEqual(Now()), $"{kind}: it is not the game that was left");
            Assert.AreEqual(kind, Cards.Shown.Kind);
            Assert.IsFalse(_root.Shell.TitleVisible);
            yield return Ready();
        }

        // --- The title ---

        [UnityTest, Timeout(60000)]
        public IEnumerator WithoutASaveTheTitleIsWhatItWas()
        {
            yield return StartAgain();
            Assert.IsNull(_root.Shell.ContinueButton);
            Assert.AreEqual("", _root.Shell.SaveText);
            StringAssert.Contains("ENTER  PLAY THE EPISODE", _root.Shell.PromptText);
            var title = _root.Shell.transform.Find("Title");
            var heading = (RectTransform)title.Find("Masthead");
            StringAssert.Contains("many sets", heading.Find("Tagline").GetComponent<TMP_Text>().text);
            foreach (var view in _root.AgentViews)
                Assert.Greater(heading.position.y - heading.rect.height * heading.lossyScale.y / 2f,
                    _root.CameraRig.Camera.WorldToScreenPoint(view.Visual.BubbleAnchor.position).y, view.name);
            Assert.AreEqual(1f, title.Find("Prompt Band").GetComponent<UnityEngine.UI.Image>().color.a);
            CheckTitleFits("fresh");
            StringAssert.DoesNotContain("E  Play the episode|", Title(_root));
            yield return Tap(Key.Space);
            Assert.AreEqual(RunState.Playing, _root.Loop.State);
            Assert.IsFalse(_root.Episode.Running);
        }

        // --build-check and the others, a second time in the same folder.
        [UnityTest, Timeout(60000)]
        public IEnumerator ACheckGoesTheSameWayTheSecondTime()
        {
            yield return StartAgain();
            string title = Title(_root);
            yield return ASave();
            byte[] old = Main;
            Assert.IsNotNull(_root.Shell.ContinueButton);

            // The first start of a program. Every scene after that is one that the game loaded again.
            typeof(GameRoot).GetField("s_restarted", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, false);
            SaveFolder.CheckForTests = true;
            yield return StartAgain();
            Assert.IsNull(_root.Shell.ContinueButton);
            Assert.AreEqual("", _root.Shell.SaveText);
            Assert.AreEqual(title, Title(_root));
            CollectionAssert.AreEqual(old, Main);
            Press(_root.Shell.FreePlayButton);
            yield return null;
            Assert.Less(Sim.Clock.GameMinutes, 482f, "it went on from the old one");
            Saves.SaveNow();
            CollectionAssert.AreEqual(old, File.ReadAllBytes(At(SaveFile.BackupName)), "the old one is the backup now");

            // Through every place and back to the Studio, always in the same folder.
            do
            {
                _root.Sets.Toggle();
                yield return null;
                Saves.SaveNow();
                Assert.AreEqual(_folder, Saves.File.Folder);
                Assert.AreEqual(_root.Sets.ActiveSetId, SavedGame.Read(Main).Place);
            }
            while (_root.Sets.ActiveSetId != "studio");
            Assert.AreEqual("", _root.Shell.NoticeText, "a file it did not look at is no second copy's");
            Assert.AreEqual(Places.Length, SavedGame.Read(Main).Places.Count);

            // And back on the title it finds its own, like any game.
            var last = _root;
            _root.ToTitle();
            yield return NextScene(last);
            Assert.IsNotNull(_root.Shell.ContinueButton);
            Assert.AreEqual(SavedGame.Read(Main).RunSeed, Saves.Game.RunSeed);
            CollectionAssert.AreNotEqual(old, Main);
        }

        IEnumerator ASave()
        {
            yield return FreePlay();
            Saves.SaveNow();
            yield return StartAgain();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator WithASaveOnlyTheKeysOnTheButtonsDoAnything()
        {
            yield return StartAgain();
            yield return ASave();
            string title = Title(_root);
            StringAssert.Contains("ENTER  Continue", title);
            StringAssert.Contains("E  Play the episode", title);
            StringAssert.Contains("F  Free play", title);
            StringAssert.Contains(SaveLines.Replaces, title);
            foreach (var key in new[] { Key.Space, Key.A, Key.C, Key.K, Key.P, Key.X, Key.Digit1, Key.Escape, Key.Tab })
            {
                yield return Tap(key);
                Assert.AreEqual(RunState.Title, _root.Loop.State, key.ToString());
            }
            yield return Tap(Key.E);
            Assert.IsTrue(_root.Episode.Running);
            yield return StartAgain();
            yield return Tap(Key.F);
            Assert.AreEqual(RunState.Playing, _root.Loop.State);
            Assert.IsFalse(_root.Episode.Running);
            yield return StartAgain();
            var last = _root;
            int seed = Saves.Game.RunSeed;
            _keys.State = new KeyboardState(Key.Enter);
            yield return null;
            yield return NextScene(last);
            Assert.AreEqual(RunState.Playing, _root.Loop.State);
            Assert.AreEqual(seed, _root.RunSeed);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheTitleSaysWhatIsWrongWithASave()
        {
            yield return StartAgain();
            yield return ASave();
            byte[] good = Main, broken = Broken(good), newer = Newer(good);

            foreach (var (main, before, line, goesOn) in new[]
            {
                (broken, good, SaveLines.OneBefore, true),
                (broken, broken, SaveLines.Damaged, false),
                (newer, good, SaveLines.OneBeforeNewer, true),
                (Older(good), good, SaveLines.OneBeforeOlder, true),
                (newer, newer, SaveLines.Newer, false),
                (Older(good), Older(good), SaveLines.Older, false),
            })
            {
                Put(SaveFile.Name, main);
                Put(SaveFile.BackupName, before);
                yield return StartAgain();
                Assert.AreEqual(line, _root.Shell.SaveText);
                Assert.AreEqual(goesOn, _root.Shell.ContinueButton != null, line);
                CheckTitleFits(line);
                CollectionAssert.AreEqual(main, Main, "looking changes nothing");
            }
            // A new game puts the old one aside and does not lose it.
            int files = Directory.GetFiles(_folder).Length;
            yield return Tap(Key.Enter);
            Assert.IsTrue(_root.Episode.Running, "with nothing to go on from, the title works as without a save");
            yield return Ready();
            Press(Cards.Buttons[0]);
            yield return null;
            yield return null;
            Saves.SaveNow();
            Assert.Greater(Directory.GetFiles(_folder).Length, files);
            Assert.AreEqual(SaveFound.Good, Again().Found);
            Assert.IsTrue(Directory.GetFiles(_folder, "game 2*older.save").Any(f => File.ReadAllBytes(f).SequenceEqual(Older(good))));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator TheTitleFitsWhenOnlyTheStudioSurvivesInTheBackup()
        {
            var places = Places.Select(id => new SavedGame.PlayedPlace(id, id == SavedGame.TestOffice
                ? new Simulation(7) : PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(id), 7))).ToArray();
            places[0].Sim.Clock.SetTimeOfDay(14, 5);
            byte[] all = SavedGame.Write("studio", 7, places);
            Put(SaveFile.Name, Newer(all));

            // Velvet changed, then the backup was cut short after Velvet.
            byte[] backup = Older(all, 1);
            int end = 16;
            for (int i = 0; i < 3; i++) // header, Studio, Velvet
                end += 36 + BitConverter.ToInt32(backup, end);
            Put(SaveFile.BackupName, backup.Take(end).ToArray());
            yield return StartAgain();
            Assert.AreEqual(5, Saves.Game.StartFresh.Count);
            StringAssert.Contains("Day 1, 14:05, the Studio", Title(_root));
            StringAssert.Contains(SaveLines.OneBeforeNewer, _root.Shell.SaveText);
            StringAssert.Contains("Velvet has changed", _root.Shell.SaveText);
            StringAssert.Contains("The Arcade, the Pool, the Story room and the Office couldn't be read", _root.Shell.SaveText);

            string folder = Environment.GetEnvironmentVariable("APHAE_SAVE_SHOTS");
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                foreach (var size in new[] { new Vector2Int(1024, 768), new Vector2Int(1280, 720) })
                    yield return Take(Path.Combine(folder, $"recovery-{size.x}x{size.y}.png"), size);
            }
            CheckTitleFits("partial backup");
            yield return Continue();
            Assert.AreEqual("studio", _root.Sets.ActiveSetId);
            Assert.AreEqual("14:05", Sim.Clock.TimeString);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator ALongListOfMissingPlacesIsCountedOnTheTitle()
        {
            var studio = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("studio"), 7);
            var places = new List<SavedGame.PlayedPlace> { new SavedGame.PlayedPlace("studio", studio) };
            for (int i = 0; i < 20; i++)
                places.Add(new SavedGame.PlayedPlace($"missing_set_{i}", studio));
            Put(SaveFile.Name, SavedGame.Write("studio", 7, places));
            yield return StartAgain();
            Assert.AreEqual("20 places have changed and will start fresh.", _root.Shell.SaveText);
            CheckTitleFits("missing places");
        }

        SaveFile Again()
        {
            var file = new SaveFile(_folder);
            file.Look();
            return file;
        }

        static byte[] Broken(byte[] save)
        {
            save = (byte[])save.Clone();
            save[500] ^= 1;
            return save;
        }

        static byte[] Newer(byte[] save)
        {
            save = (byte[])save.Clone();
            save[8]++;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                Array.Copy(sha.ComputeHash(save, 0, 12), 0, save, 12, 4);
            return save;
        }

        static byte[] Made(string how, byte[] save) => how == "damaged" ? Broken(save) : how == "older" ? Older(save) : how == "newer" ? Newer(save) : save;

        // Somebody in it whom this version does not know. Same length, and its checks are right.
        static byte[] Older(byte[] save, int place = 0)
        {
            save = (byte[])save.Clone();
            int at = 16 + 36 + BitConverter.ToInt32(save, 16);
            for (int i = 0; i < place; i++)
                at += 36 + BitConverter.ToInt32(save, at);
            int count = BitConverter.ToInt32(save, at);
            byte[] name = System.Text.Encoding.UTF8.GetBytes("alice");
            for (int i = at + 36; i < at + 36 + 200; i++)
                if (name.Select((b, n) => save[i + n] == b).All(same => same))
                {
                    save[i] = (byte)'z';
                    break;
                }
            using (var sha = System.Security.Cryptography.SHA256.Create())
                Array.Copy(sha.ComputeHash(save, at + 36, count), 0, save, at + 4, 32);
            if (place == 0)
                Assert.AreEqual(SaveProblem.Older, Assert.Throws<SaveException>(() => SavedGame.Read(save)).Problem);
            else
                Assert.AreEqual(1, SavedGame.Read(save).StartFresh.Count - SavedGame.Read(save).DamagedPlaces.Count);
            return save;
        }

        void CheckTitleFits(string where)
        {
            Canvas.ForceUpdateCanvases();
            var title = _root.Shell.transform.Find("Title");
            var labels = title.GetComponentsInChildren<TMP_Text>().Where(l => l.name != "Name Shadow").ToList();
            Rect In(RectTransform rect)
            {
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            // The boxes of the name and the line under it always overlapped. What is written in them must not.
            Rect Letters(TMP_Text text)
            {
                Vector2 low = text.transform.TransformPoint(text.textBounds.min), high = text.transform.TransformPoint(text.textBounds.max);
                return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
            }
            foreach (var label in labels)
                label.ForceMeshUpdate();
            var screen = In((RectTransform)_root.Shell.transform);
            foreach (var label in labels)
            {
                Assert.IsFalse(label.isTextOverflowing, $"{where}: cuts off {label.text}");
                var rect = In(label.rectTransform);
                Assert.IsTrue(rect.xMin >= screen.xMin && rect.xMax <= screen.xMax && rect.yMin >= screen.yMin && rect.yMax <= screen.yMax, $"{where}: off the screen: {label.text}");
                foreach (var other in labels)
                    Assert.IsTrue(other == label || !Letters(other).Overlaps(Letters(label)), $"{where}: \"{label.text}\" is over \"{other.text}\"");
            }
        }

        // --- When it saves ---

        [UnityTest, Timeout(60000)]
        public IEnumerator ANewGameLeavesTheOldSaveUntilItsFirstCardIsClosed()
        {
            yield return StartAgain();
            yield return ASave();
            byte[] old = Main;
            Press(_root.Shell.EpisodeButton);
            yield return Ready();
            Saves.SaveNow();
            CollectionAssert.AreEqual(old, Main, "a wrong click cost the old game");
            Press(Cards.Buttons[0]);
            yield return null;
            yield return null;
            Saves.SaveNow();
            Assert.IsNotNull(SavedGame.Read(Main).Episode);
            CollectionAssert.AreEqual(old, File.ReadAllBytes(At(SaveFile.BackupName)));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator ANewGameOfFreePlayLeavesTheOldSaveForAMinute()
        {
            yield return StartAgain();
            yield return ASave();
            byte[] old = Main;
            Press(_root.Shell.FreePlayButton);
            yield return null;
            var played = typeof(SaveKeeper).GetField("_played", BindingFlags.NonPublic | BindingFlags.Instance);
            played.SetValue(Saves, SaveKeeper.WorthKeepingSeconds - 2f);
            yield return null;
            Saves.SaveNow();
            CollectionAssert.AreEqual(old, Main);
            yield return new WaitForSecondsRealtime(2.5f);
            Saves.SaveNow();
            CollectionAssert.AreNotEqual(old, Main);
        }

        // Going on from the one before gives the last one another name, so a look at it must not.
        [UnityTest, Timeout(60000)]
        public IEnumerator GoingOnFromTheOneBeforeLeavesBothUntilItHasReallyGoneOn([Values("newer", "older", "damaged")] string how)
        {
            yield return StartAgain();
            yield return ASave();
            byte[] good = Main, last = Made(how, good);
            Put(SaveFile.Name, last);
            Put(SaveFile.BackupName, good);
            void Same(string when)
            {
                CollectionAssert.AreEqual(last, Main, when);
                CollectionAssert.AreEqual(good, File.ReadAllBytes(At(SaveFile.BackupName)), when);
                Assert.AreEqual(2, Directory.GetFiles(_folder).Length, when);
            }
            yield return StartAgain();
            yield return Continue();
            Saves.SendMessage("OnApplicationFocus", false);
            yield return new WaitForSecondsRealtime(0.3f);
            Same("the window lost focus");
            Saves.SendMessage("OnApplicationQuit");
            Same("on quitting");
            var title = _root;
            _root.ToTitle();
            yield return NextScene(title);
            Same("on the way to the title");

            yield return Continue();
            var played = typeof(SaveKeeper).GetField("_played", BindingFlags.NonPublic | BindingFlags.Instance);
            played.SetValue(Saves, SaveKeeper.WorthKeepingSeconds - 2f);
            yield return null;
            Saves.SaveNow();
            Same("before the minute is over");
            yield return new WaitForSecondsRealtime(2.5f);
            Saves.SaveNow();
            CollectionAssert.AreEqual(good, File.ReadAllBytes(At(SaveFile.BackupName)));
            CollectionAssert.AreEqual(last, File.ReadAllBytes(Directory.GetFiles(_folder, $"game 2*{how}.save").Single()));
            Assert.AreEqual(SaveFound.Good, Again().Found);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator GoingOnFromTheOneBeforeIsSavedWithTheFirstChoice()
        {
            yield return StartAgain();
            Press(_root.Shell.EpisodeButton);
            yield return Ready();
            Press(Cards.Buttons[0]);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice);
            yield return null;
            Saves.SaveNow();
            byte[] good = Main;
            Put(SaveFile.Name, Newer(good));
            Put(SaveFile.BackupName, good);
            yield return StartAgain();
            yield return Continue();
            yield return Ready();
            Saves.SaveNow();
            CollectionAssert.AreEqual(Newer(good), Main);
            yield return Saved("the choice", () => Episode.Answer(1));
            Assert.AreEqual(SaveFound.Good, Again().Found);
            CollectionAssert.AreEqual(good, File.ReadAllBytes(At(SaveFile.BackupName)));
            CollectionAssert.AreEqual(Newer(good), File.ReadAllBytes(Directory.GetFiles(_folder, "game 2*newer.save").Single()));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ItSavesByItself()
        {
            yield return StartAgain();
            Press(_root.Shell.EpisodeButton);
            yield return Ready();
            yield return Saved("a card was closed", () => Press(Cards.Buttons[0]));
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice);
            yield return null;
            yield return Saved("a choice", () => Episode.Answer(1));
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            yield return null;
            Episode.StartCut();
            yield return null;
            yield return Saved("a change to the cut", () => Episode.PickMoment(Episode.Card.Moments[0].Id));
            Episode.LeaveCut();
            Episode.KeepWatching();
            yield return null;
            yield return Saved("a move", () => Sim.Producer.Issue(ProducerMove.PlantRumour, Sim.Agents[0], Sim.Agents[1]));
            yield return Saved("another place", () => _root.Sets.Toggle());
            yield return Saved("the window lost focus", () => Saves.SendMessage("OnApplicationFocus", false));
            var since = typeof(SaveKeeper).GetField("_since", BindingFlags.NonPublic | BindingFlags.Instance);
            yield return Saved("half a minute", () => since.SetValue(Saves, SaveKeeper.EverySeconds));
            var last = _root;
            float at = Sim.Clock.GameMinutes;
            _root.ToTitle();
            yield return NextScene(last);
            Assert.AreEqual(at, Saves.Game.Sim.Clock.GameMinutes, 0.1f, "on the way to the title");
        }

        IEnumerator Saved(string when, Action what)
        {
            // Whatever was on its way has arrived.
            yield return new WaitForSecondsRealtime(0.3f);
            int before = Saves.Written;
            what();
            float until = Time.realtimeSinceStartup + 3f;
            while (Saves.Written == before && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.Greater(Saves.Written, before, when);
        }

        // --- When it cannot ---

        [UnityTest, Timeout(60000)]
        public IEnumerator ALockedFolderIsSaidOnceAndTheGameGoesOn()
        {
            yield return StartAgain();
            yield return ASave();
            yield return Continue();
            byte[] old = Main;
            Mode("500");
            try
            {
                yield return Tried();
                Assert.AreEqual(SaveLines.CannotWrite, _root.Shell.NoticeText);
                CollectionAssert.AreEqual(old, Main);
                yield return new WaitForSecondsRealtime(9f);
                Assert.AreEqual("", _root.Shell.NoticeText);
                yield return Tried();
                Assert.AreEqual("", _root.Shell.NoticeText, "it said so twice");
                Assert.IsTrue(_root.Loop.IsPlaying);
                Assert.IsFalse(Saves.Broken);
            }
            finally
            {
                Mode("700");
            }
            yield return Tried();
            CollectionAssert.AreNotEqual(old, Main);
        }

        IEnumerator Tried()
        {
            yield return new WaitForSecondsRealtime(0.2f);
            Saves.SaveNow();
            yield return null;
        }

        void Mode(string mode)
        {
            using (var chmod = System.Diagnostics.Process.Start("/bin/chmod", $"{mode} \"{_folder}\""))
                chmod.WaitForExit();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator ASecondCopyStopsSavingAndSaysSoOnce([Values] bool continues)
        {
            yield return StartAgain();
            if (continues)
            {
                yield return ASave();
                yield return Continue();
            }
            else
            {
                Press(_root.Shell.FreePlayButton); // neither of the two has ever saved
                yield return null;
            }
            yield return Tried();
            Assert.AreEqual("", _root.Shell.NoticeText);
            Assert.AreEqual(1, Saves.Written);

            byte[] theirs = SavedGame.Write("arcade", 5, new[] { new SavedGame.PlayedPlace("arcade", PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("arcade"), 5)) });
            Again().Write(theirs);
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Tried();
            Assert.AreEqual(SaveLines.OpenTwice, _root.Shell.NoticeText);
            Assert.AreEqual("Aphae is open twice, so this one has stopped saving.", SaveLines.OpenTwice);
            CheckNoticeFits();
            CollectionAssert.AreEqual(theirs, Main);
            yield return new WaitForSecondsRealtime(9f);
            Assert.AreEqual("", _root.Shell.NoticeText);
            yield return Tried();
            Saves.Broke(); // it has already said that it stopped saving
            yield return null;
            yield return null;
            Assert.AreEqual("", _root.Shell.NoticeText, "it said so twice");
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.AreEqual(1, Saves.Written);
            CollectionAssert.AreEqual(theirs, Main);
        }

        // The save says a secret belongs to somebody who does not exist, and its checks are right. That reads, and goes wrong when the secret gets out.
        IEnumerator GoOnFromASaveThatWillBreak()
        {
            yield return StartAgain();
            yield return FreePlay();
            SecretsOfNobody();
            Put(SaveFile.Name, Now());
            yield return StartAgain();
            yield return Continue();
            yield return new WaitForSecondsRealtime(0.3f);
            Saves.SaveNow();
            Assert.IsFalse(Saves.Broken);
        }

        void SecretsOfNobody()
        {
            foreach (var secret in Sim.Secrets.All)
                typeof(Secret).GetField("<Owner>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(secret, "nobody");
        }

        void CheckNoticeFits()
        {
            var notice = (RectTransform)_root.Shell.transform.Find("Notice");
            foreach (var shape in Shapes)
            {
                float centre = shape.x / 2f + notice.anchoredPosition.x;
                Assert.Greater(centre - notice.rect.width / 2f, 0f);
                Assert.Less(centre + notice.rect.width / 2f, shape.x - _root.Producer.RightReserve, "it is over the Producer button");
            }
        }

        // Half of a step, and then an error. As often as asked, and every time in another frame.
        IEnumerator Break(int times)
        {
            var air = typeof(Secrets).GetMethod("Air", BindingFlags.NonPublic | BindingFlags.Instance);
            var sim = Sim;
            int thrown = 0, frame = -1;
            void Out(float _)
            {
                var secret = sim.Secrets.All.FirstOrDefault(s => !s.Exposed);
                if (thrown >= times || frame == Time.frameCount || secret == null)
                    return;
                thrown++;
                frame = Time.frameCount;
                air.Invoke(sim.Secrets, new object[] { secret });
            }
            for (int i = 0; i < times; i++)
                LogAssert.Expect(LogType.Exception, new Regex("NullReferenceException|TargetInvocationException"));
            sim.Clock.TimeTick += Out;
            float until = Time.realtimeSinceStartup + 10f;
            while (thrown < times && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.AreEqual(times, thrown);
            yield return null;
            Assert.IsTrue(Saves.Broken);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator AfterAnErrorInAStepNothingIsSavedAndTheKeptSaveGoesOn()
        {
            yield return GoOnFromASaveThatWillBreak();
            byte[] good = Main, before = File.ReadAllBytes(At(SaveFile.BackupName));
            int files = Directory.GetFiles(_folder).Length;
            float at = SavedGame.Read(good).Sim.Clock.GameMinutes;
            yield return Break(1);

            void Same(string when)
            {
                Assert.IsTrue(good.SequenceEqual(Main), when + ": a broken game took the place of a good save");
                Assert.IsTrue(before.SequenceEqual(File.ReadAllBytes(At(SaveFile.BackupName))), when + ": the backup");
                Assert.AreEqual(files, Directory.GetFiles(_folder).Length, when);
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Same("the step itself");
            typeof(SaveKeeper).GetField("_since", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(Saves, SaveKeeper.EverySeconds);
            yield return new WaitForSecondsRealtime(0.5f);
            Same("half a minute");
            _root.Sets.Toggle();
            yield return new WaitForSecondsRealtime(0.5f);
            Same("another place");
            Saves.SendMessage("OnApplicationFocus", false);
            yield return new WaitForSecondsRealtime(0.5f);
            Same("the window lost focus");
            Saves.SendMessage("OnApplicationQuit");
            Same("on quitting");
            var last = _root;
            _root.ToTitle();
            yield return NextScene(last);
            Same("on the way to the title");

            // Without starting the program again: the save, not the broken game, and it saves again.
            Assert.AreEqual(at, Saves.Game.Sim.Clock.GameMinutes);
            yield return Continue();
            Assert.IsFalse(Saves.Broken);
            Assert.Less(Sim.Clock.GameMinutes, at + 5f);
            Assert.IsFalse(Sim.Secrets.All.Any(s => s.Exposed), "this is the broken game");
            yield return new WaitForSecondsRealtime(1.5f);
            Saves.SaveNow();
            Assert.Greater(SavedGame.Read(Main).Sim.Clock.GameMinutes, at);
            Assert.AreEqual("", _root.Shell.NoticeText);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator AnErrorIsSaidOnce()
        {
            yield return GoOnFromASaveThatWillBreak();
            yield return Break(1);
            yield return null;
            Assert.AreEqual(SaveLines.Stopped, _root.Shell.NoticeText);
            CheckNoticeFits();
            yield return new WaitForSecondsRealtime(SaveLines.Stopped.Length * 0.1f + 1f);
            Assert.AreEqual("", _root.Shell.NoticeText);
            yield return Break(2);
            for (int i = 0; i < 30; i++)
            {
                Assert.AreEqual("", _root.Shell.NoticeText, "it said so again");
                yield return null;
            }
        }

        // What was put together before the error is whole, and may still arrive.
        [UnityTest, Timeout(60000)]
        public IEnumerator ASaveOnItsWayWhenTheErrorComesStillArrives()
        {
            yield return GoOnFromASaveThatWillBreak();
            yield return new WaitForSecondsRealtime(0.3f);
            byte[] then = Now();
            Saves.Save();
            Saves.Broke();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(then.SequenceEqual(Main));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator AnErrorBeforeTheFirstSaveIsSaidOnceAndSaysToStartOver()
        {
            yield return StartAgain();
            Press(_root.Shell.FreePlayButton);
            yield return null;
            SecretsOfNobody();
            yield return Break(1);
            yield return null;
            Assert.AreEqual(SaveLines.StoppedWithNone, _root.Shell.NoticeText);
            CheckNoticeFits();
            yield return new WaitForSecondsRealtime(SaveLines.StoppedWithNone.Length * 0.1f + 1f);
            Assert.AreEqual("", _root.Shell.NoticeText);
            yield return Break(2);
            for (int i = 0; i < 30; i++)
            {
                Assert.AreEqual("", _root.Shell.NoticeText, "it said so again");
                yield return null;
            }
            Saves.SaveNow();
            Assert.IsFalse(File.Exists(At(SaveFile.Name)));
        }

        // Whatever the line says has to be there when the game starts again.
        [UnityTest, Timeout(60000)]
        public IEnumerator WhatTheLineAboutAnErrorPromisesIsTrueAfterARestart(
            [Values("good", "newer", "older", "damaged")] string last, [Values("good", "damaged", "none")] string before)
        {
            yield return StartAgain();
            yield return ASave();
            byte[] good = Main;
            Put(SaveFile.Name, Made(last, good));
            if (before != "none")
                Put(SaveFile.BackupName, Made(before, good));
            bool goesOn = last == "good" || before == "good";
            foreach (bool continues in goesOn ? new[] { false, true } : new[] { false })
            {
                yield return StartAgain();
                if (continues)
                {
                    yield return Continue();
                }
                else
                {
                    Press(_root.Shell.FreePlayButton); // another game, which has not saved yet
                    yield return null;
                }
                Saves.Broke();
                yield return null;
                yield return null;
                Assert.AreEqual(0, Saves.Written);
                Assert.AreEqual(goesOn ? SaveLines.Stopped : SaveLines.StoppedWithNone, _root.Shell.NoticeText);
                Saves.SendMessage("OnApplicationQuit");

                yield return StartAgain();
                Assert.AreEqual(goesOn, _root.Shell.ContinueButton != null);
                if (goesOn)
                {
                    yield return Continue();
                }
                else
                {
                    yield return Tap(Key.Enter);
                    Assert.IsTrue(_root.Episode.Running, "it does not start over");
                }
                Assert.IsFalse(Saves.Broken);
                Assert.AreEqual("", _root.Shell.NoticeText);
            }
        }

        // The error comes while the very first save is on its way: what is true is known when it has arrived, or has not.
        [UnityTest, Timeout(60000)]
        public IEnumerator AnErrorDuringTheFirstSaveWaitsForTheDisk([Values] bool arrives)
        {
            yield return StartAgain();
            Press(_root.Shell.FreePlayButton);
            yield return null;
            var disk = new System.Threading.Tasks.TaskCompletionSource<bool>();
            typeof(SaveKeeper).GetField("_writing", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(Saves, disk.Task);
            Saves.Broke();
            yield return null;
            yield return null;
            Assert.AreEqual("", _root.Shell.NoticeText);
            if (arrives)
                disk.SetResult(true);
            else
                disk.SetException(new IOException());
            yield return null;
            yield return null;
            Assert.AreEqual(arrives ? SaveLines.Stopped : SaveLines.StoppedWithNone, _root.Shell.NoticeText);
        }

        // --- Pictures, by name ---

        [UnityTest, Explicit("Saves pictures of the title and the notice to the folder in APHAE_SAVE_SHOTS."), Timeout(300000)]
        public IEnumerator TakePictures()
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_SAVE_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(folder), "set APHAE_SAVE_SHOTS");
            Directory.CreateDirectory(folder);
            IEnumerator Shoot(string name)
            {
                foreach (var size in new[] { new Vector2Int(1024, 768), new Vector2Int(1280, 720) })
                    yield return Take(Path.Combine(folder, $"{name}-{size.x}x{size.y}.png"), size);
            }
            yield return StartAgain();
            yield return Shoot("title-no-save");
            yield return ASave();
            yield return Shoot("title-save");
            byte[] good = Main, broken = Broken(good), newer = Newer(good);
            var arcade = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("arcade"), 1);
            byte[] two = SavedGame.Write("studio", 1, new[] { new SavedGame.PlayedPlace("studio", SavedGame.Read(good).Sim), new SavedGame.PlayedPlace("arcade", arcade) }), torn = (byte[])two.Clone();
            torn[torn.Length - 50] ^= 1;
            foreach (var (name, main, before) in new[]
            {
                ("one-before", broken, good), ("one-before-newer", newer, good), ("one-before-older", Older(good), good),
                ("damaged", broken, broken), ("newer", newer, newer), ("older", Older(good), Older(good)),
                ("place-changed", Older(two, 1), good), ("place-damaged", torn, good),
            })
            {
                Put(SaveFile.Name, main);
                Put(SaveFile.BackupName, before);
                yield return StartAgain();
                yield return Shoot("title-" + name);
            }
            Put(SaveFile.Name, good);
            yield return StartAgain();
            yield return Continue();
            yield return new WaitForSecondsRealtime(1f);
            _root.Shell.ShowNotice(SaveLines.CannotWrite);
            yield return Shoot("notice-in-play");
            _root.Shell.ShowNotice(SaveLines.Stopped);
            yield return Shoot("notice-stopped");
            _root.Shell.ShowNotice(SaveLines.StoppedWithNone);
            yield return Shoot("notice-stopped-with-none");
            _root.Shell.ShowNotice(SaveLines.OpenTwice);
            yield return Shoot("notice-open-twice");
            _root.ToTitle();
            yield return StartAgain();
            Press(_root.Shell.EpisodeButton);
            yield return Ready();
            _root.Shell.ShowNotice(SaveLines.CannotWrite);
            yield return Shoot("notice-over-a-card");
        }
    }
}
