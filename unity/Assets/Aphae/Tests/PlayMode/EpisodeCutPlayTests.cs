using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    /// <summary>Cutting the episode in the real game: the desk with the mouse and with the keys, the grades, the night and the morning.</summary>
    [KeepsSavedSettings]
    public class EpisodeCutPlayTests : EpisodeInPlay
    {
        IEnumerator ToTheWrap(EpisodeChoice choice = EpisodeChoice.Air)
        {
            _root.Episode.Begin();
            Episode.SkipOpening();
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice);
            Episode.Answer((int)choice - 1);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Ready();
        }

        static T Make<T>(params (string name, object value)[] fields) where T : new()
        {
            var made = new T();
            foreach (var (name, value) in fields)
                typeof(T).GetProperty(name).SetValue(made, value);
            return made;
        }

        // For everything on the desk and the grades, the longest the data has for its place.
        List<CutMoment> LongestMoments(int picked)
        {
            var words = Episode.Words;
            var agents = Episode.Sim.Agents.OrderByDescending(a => CastNames.Of(a).Length).ToList();
            words.With("who", agents[0]).With("other", agents[1]).With("about", agents[1]);
            var captions = words.Shared.Where(e => e.key.StartsWith("cut_clip_")).Select(e => words.Say(e.key)).OrderByDescending(t => t.Length).ToList();
            var lines = SecretPool.Load().Characters.SelectMany(c => c.secrets).Select(e => e.text).OrderByDescending(t => t.Length).ToList();
            var tags = words.Shared.Where(e => e.key.StartsWith("cut_tag_")).OrderByDescending(e => e.say[0].Length).ToList();
            return Enumerable.Range(0, 9).Select(i => Make<CutMoment>(("Id", i), ("Tag", tags[0].key.Substring(8)), ("TagWord", tags[0].say[0]), ("Time", "20:00"),
                ("Caption", captions[i]), ("Line", lines[i]), ("Who", agents[0]), ("Place", i < picked ? i : -1))).ToList();
        }

        string[] PlaceNames() => new[] { Episode.Words.Say("cut_opening"), Episode.Words.Say("cut_middle"), Episode.Words.Say("cut_ending") };

        [UnityTest]
        public IEnumerator TheFullestDeskAndGradesFitEveryWindow([Values("desk", "full desk", "grades")] string card)
        {
            _root.Episode.Begin();
            yield return null;
            bool grades = card == "grades";
            int picked = card == "desk" ? 0 : 3;
            var words = Episode.Words;
            var moments = LongestMoments(picked);
            var agents = Episode.Sim.Agents.OrderByDescending(a => CastNames.Of(a).Length).ToList();
            words.With("clip", moments[0].Caption).With("Clip", moments[0].Caption).With("second", moments[1].Caption).With("Second", moments[1].Caption).With("when", "08:00");
            var audiences = new List<CutAudience>();
            foreach (string id in new[] { "blankets", "keyholes" })
            {
                var all = words.Shared.Where(e => e.key.StartsWith($"cut_{id}_") && e.key != $"cut_{id}_taste").ToList();
                List<string> Said(Func<string, bool> which) => all.Where(e => which(e.key)).Select(e => e.say.Select((_, i) => words.Say(e.key, i)).OrderByDescending(t => t.Length).First()).OrderByDescending(t => t.Length).ToList();
                bool IsSummary(string key) => key.Length == $"cut_{id}_A".Length;
                audiences.Add(Make<CutAudience>(("Id", id), ("Name", words.Say("cut_" + id)), ("Taste", words.Say($"cut_{id}_taste")), ("Letter", "B"),
                    ("Summary", Said(IsSummary)[0]), ("Comments", Said(key => !IsSummary(key)).Take(3).ToList())));
            }
            string secret = words.Shared.Where(e => e.key.StartsWith("cut_secret_")).Select(e => words.Say(e.key)).OrderByDescending(t => t.Length).First();
            var warnings = agents.Take(3).Select(a => Line(words.With("who", a).With("secret", secret).Say("cut_gets_out"), a)).ToList();
            EpisodeOption Option(string key) => new EpisodeOption(words.Say(key));
            Cards.Show(grades
                ? MakeCard(("Kind", EpisodeCardKind.Grades), ("Heading", words.Say("cut_grades_heading")), ("Moments", moments.Take(3).ToList()), ("Audiences", audiences), ("Places", PlaceNames()),
                    ("Lines", new[] { Line(words.With("names", EpisodeWords.Names(agents.Take(3).ToList())).Say("cut_some_mind")) }), ("Warnings", warnings),
                    ("Options", new[] { Option("cut_button_change"), Option("button_again"), Option("button_watch") }))
                : MakeCard(("Kind", EpisodeCardKind.Cut), ("Heading", words.Say("cut_heading")), ("Small", words.Say("cut_empty")), ("Moments", moments), ("Audiences", audiences), ("Places", PlaceNames()),
                    ("Lines", new[] { Line(words.Say("cut_how")) }), ("Options", new[] { Option("cut_button_show"), Option("cut_button_back") })));
            yield return CheckLayout();
        }

        [UnityTest]
        public IEnumerator TheNightFitsEveryWindow()
        {
            _root.Episode.Begin();
            yield return null;
            Cards.Show(MakeCard(("Kind", EpisodeCardKind.Night), ("Heading", Episode.Words.Say("cut_night")),
                ("Lines", new[] { Line(Episode.Words.With("when", "08:00").Say("cut_night_body")) }), ("Options", new EpisodeOption[0])));
            yield return CheckLayout();
        }

        [UnityTest]
        public IEnumerator TheEpisodeCanBeCutWithTheMouseAlone()
        {
            yield return ToTheWrap();
            DropKeyboard();
            Press(Cards.Buttons[0]);
            Assert.AreEqual(EpisodeCardKind.Cut, Cards.Shown.Kind);
            yield return CheckLayout();
            yield return Ready();
            Assert.IsFalse(Cards.Buttons[0].interactable, "there is nothing to show yet");
            var ids = Episode.Cut.footage.Select(c => c.id).ToArray();
            Assert.AreEqual(ids.Length, Cards.Moments.Count);
            foreach (int i in new[] { 4, 0, 2 })
            {
                Press(Cards.Moments[i]);
                yield return null;
            }
            CollectionAssert.AreEqual(new[] { ids[4], ids[0], ids[2] }, Episode.Cut.picks);
            Press(Cards.PlaceButtons[1]);
            yield return null;
            CollectionAssert.AreEqual(new[] { ids[4], -1, ids[2] }, Episode.Cut.picks);
            Assert.IsFalse(Cards.Buttons[0].interactable);
            Press(Cards.Moments[1]);
            yield return null;
            Press(Cards.Swaps[0]);
            yield return null;
            CollectionAssert.AreEqual(new[] { ids[1], ids[4], ids[2] }, Episode.Cut.picks);
            yield return CheckLayout();
            Press(Cards.Buttons[0]);
            Assert.AreEqual(EpisodeCardKind.Grades, Cards.Shown.Kind);
            yield return CheckLayout();
            yield return Ready();
            Press(Cards.Buttons[0]);
            Assert.AreEqual(EpisodeCardKind.Cut, Cards.Shown.Kind, "the cut can be changed");
            CollectionAssert.AreEqual(new[] { ids[1], ids[4], ids[2] }, Episode.Cut.picks);
            yield return Ready();
            Press(Cards.Buttons[1]);
            Assert.AreEqual(EpisodeCardKind.Wrap, Cards.Shown.Kind);
        }

        [UnityTest]
        public IEnumerator TheEpisodeCanBeCutWithTheKeysAndTheNightIsQuiet()
        {
            yield return ToTheWrap(EpisodeChoice.Bury);
            yield return Tap(Key.Enter);
            Assert.AreEqual(EpisodeCardKind.Cut, Cards.Shown.Kind);
            yield return Ready();
            var ids = Episode.Cut.footage.Select(c => c.id).ToArray();
            yield return Tap(Key.Enter);
            Assert.AreEqual(EpisodeCardKind.Cut, Cards.Shown.Kind, "there was nothing to show yet");
            yield return Tap(Key.Digit1);
            yield return Tap(Key.Digit3);
            yield return Tap(Key.Numpad2);
            CollectionAssert.AreEqual(new[] { ids[0], ids[2], ids[1] }, Episode.Cut.picks);
            yield return Tap(Key.N);
            yield return Tap(Key.M);
            CollectionAssert.AreEqual(new[] { ids[2], ids[1], ids[0] }, Episode.Cut.picks);
            yield return Tap(Key.Backspace);
            yield return Tap(Key.Digit4);
            CollectionAssert.AreEqual(new[] { ids[2], ids[1], ids[3] }, Episode.Cut.picks);
            yield return Tap(Key.B);
            Assert.AreEqual(EpisodeCardKind.Wrap, Cards.Shown.Kind);
            yield return Ready();
            yield return Tap(Key.Space);
            yield return Ready();
            yield return Tap(Key.Enter);
            Assert.AreEqual(EpisodeCardKind.Grades, Cards.Shown.Kind);
            yield return Ready();
            foreach (var key in new[] { Key.Enter, Key.Space, Key.O, Key.G, Key.Digit1 })
                yield return Tap(key);
            Assert.AreEqual(EpisodeCardKind.Grades, Cards.Shown.Kind, "a key left it at this cut by mistake");
            yield return Tap(Key.C);
            Assert.AreEqual(EpisodeCardKind.Cut, Cards.Shown.Kind);
            yield return Ready();
            yield return Tap(Key.Enter);
            yield return Ready();

            // The night: the whole room goes on behind the card, and nothing of it gets out.
            var sim = Episode.Sim;
            int lines = 0, done = 0;
            sim.Conversations.LineSpoken += (_, __, ___, ____, _____, ______) => lines++;
            sim.InteractionFinished += (_, __) => done++;
            _keys.State = new KeyboardState(Key.K);
            while (Cards.Shown.Kind != EpisodeCardKind.Night)
                yield return null;
            int played = _root.Audio.PlayedCount, floated = _root.Floating.CreatedCount;
            float before = Time.realtimeSinceStartup, slowest = 0f;
            var keys = new[] { Key.O, Key.G, Key.Space, Key.Period };
            for (int frame = 0; _root.Episode.Running; frame++)
            {
                _keys.State = frame % 2 == 0 && frame / 2 < keys.Length ? new KeyboardState(keys[frame / 2]) : new KeyboardState();
                Assert.Less(Time.realtimeSinceStartup - before, 60f, "the night does not end");
                Assert.AreEqual(0, _root.Bubbles.VisibleCount, "a bubble at night");
                Assert.IsFalse(_root.Hud.Canvas.enabled);
                Assert.IsFalse(_root.CloseUp.Active);
                Assert.IsTrue(Cards.Canvas.enabled);
                Assert.AreEqual(played, _root.Audio.PlayedCount, "a sound at night");
                slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
                yield return null;
            }
            Debug.Log($"[cut] the night took {Time.realtimeSinceStartup - before:0.0} s, longest frame {slowest * 1000f:0} ms, {lines} lines and {done} things done in it");
            Assert.Greater(lines, 10);
            Assert.Greater(done, 10);
            Assert.AreEqual(played, _root.Audio.PlayedCount);
            Assert.AreEqual(floated, _root.Floating.CreatedCount);

            // The morning: free play, with everything back.
            Assert.IsFalse(_root.Hushed);
            Assert.IsFalse(Cards.Canvas.enabled);
            Assert.IsTrue(_root.Hud.Canvas.enabled);
            Assert.AreSame(sim, _root.ActiveSim);
            Assert.AreEqual(5, _root.AgentViews.Count);
            StringAssert.StartsWith("08:0", sim.Clock.TimeString);
            yield return null;
            Assert.IsTrue(_root.Episode.Note.Showing);
            Assert.AreEqual(Episode.Words.Say("cut_watched"), _root.Episode.Note.Text);
            Assert.IsTrue(_root.CameraRig.InputEnabled && _root.Selection.InputEnabled);
            float from = sim.Clock.GameMinutes;
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.Greater(sim.Clock.GameMinutes, from);
            lines = 0;
            for (int i = 0; i < 60 * 600 && _root.Bubbles.VisibleCount == 0; i++)
                sim.Tick(1f / 60f);
            Assert.Greater(_root.Bubbles.VisibleCount, 0, "the bubbles never came back");
        }

        // --- Pictures ---

        const string ShotsVariable = "APHAE_CUT_SHOTS";

        /// <summary>Pictures of every new screen at two sizes, in the folder the variable names. Without it there is nothing to do.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Pictures()
        {
            string folder = Environment.GetEnvironmentVariable(ShotsVariable);
            if (string.IsNullOrEmpty(folder))
                Assert.Ignore($"set {ShotsVariable} to a folder to take pictures");
            Directory.CreateDirectory(folder);
            // A day with a booth secret that is still in, so that there is a warning.
            FootageClip secret = null;
            for (int day = 0; day < 8 && secret == null; day++)
            {
                if (day > 0)
                    yield return Scene();
                yield return ToTheWrap(EpisodeChoice.Warn);
                var still = Episode.Sim.Secrets.Admissions.Where(a => a.Secret != null && !a.Secret.Exposed).Select(a => a.Secret.Id).ToList();
                Episode.StartCut();
                secret = Episode.Cut.footage.FirstOrDefault(c => c.kind == "confession" && still.Contains(c.secret));
                Episode.LeaveCut();
            }
            Assert.IsNotNull(secret, "every secret was out by the evening");
            yield return Ready();
            yield return Shoot("wrap");
            Press(Cards.Buttons[0]);
            yield return null;
            yield return Shoot("desk");
            yield return Ready();
            Episode.PickMoment(secret.id);
            foreach (var clip in Episode.Cut.footage.Where(c => c.kind != "confession").Take(2).ToList())
                Episode.PickMoment(clip.id);
            yield return null;
            yield return Shoot("desk-full");
            yield return Ready();
            Press(Cards.Buttons[0]);
            yield return null;
            Assert.IsNotEmpty(Episode.Card.Warnings);
            yield return Shoot("grades");
            yield return Ready();
            Press(Cards.Buttons[2]);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shoot("night");
            while (_root.Episode.Running)
                yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shoot("morning");
            yield return new WaitForSecondsRealtime(4.5f);
            yield return Shoot("morning-later");

            IEnumerator Shoot(string name)
            {
                foreach (var size in new[] { new Vector2Int(1024, 768), new Vector2Int(1280, 720) })
                    yield return Take(Path.Combine(folder, $"{name}-{size.x}x{size.y}.png"), size);
            }
        }

        // The room and every canvas over it, as a window of that size shows them.
        IEnumerator Take(string path, Vector2Int size)
        {
            var camera = _root.CameraRig.Camera;
            var target = new RenderTexture(size.x, size.y, 24);
            var before = camera.targetTexture;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
            try
            {
                camera.targetTexture = target;
                foreach (var canvas in canvases)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 2f;
                }
                for (int i = 0; i < 4; i++)
                    yield return null;
                Canvas.ForceUpdateCanvases();
                if (!target.IsCreated())
                    target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var active = RenderTexture.active;
                RenderTexture.active = target;
                var picture = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                picture.Apply();
                RenderTexture.active = active;
                File.WriteAllBytes(path, picture.EncodeToPNG());
                UnityEngine.Object.Destroy(picture);
            }
            finally
            {
                foreach (var canvas in canvases.Where(c => c != null))
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.worldCamera = null;
                }
                camera.targetTexture = before;
                target.Release();
            }
            yield return null;
            yield return null; // the cards are laid out for the window again
        }
    }
}
