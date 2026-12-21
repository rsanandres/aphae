using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class WitnessBoardPlayTests : EpisodeInPlay
    {
        Transform Board => _root.Shell.transform.Find("Witness board");
        bool Shows(string text) => Board.GetComponentsInChildren<TMP_Text>().Any(t => t.text == text);
        Button Control(string name) => Board.GetComponentsInChildren<Button>().Single(b => b.name == name);
        Button Entry => _root.Shell.transform.Find("Pause/Body/Button B   Witness board").GetComponent<Button>();

        IEnumerator Capture(string stage)
        {
            if (Environment.GetEnvironmentVariable("APHAE_BOARD_SHOTS") != "1")
                yield break;
            string folder = Path.Combine(Application.dataPath, "../docs/screenshots/witness-board");
            Directory.CreateDirectory(folder);
            foreach (var size in new[] { new Vector2Int(1024, 768), new Vector2Int(1280, 720) })
                yield return Take(Path.Combine(folder, $"{stage}-{size.x}x{size.y}.png"), size);
        }

        void CheckBoard()
        {
            Assert.AreEqual(RunState.Paused, _root.Loop.State);
            Assert.IsFalse(_root.Shell.PauseVisible);
            Assert.AreEqual(5, Board.GetComponentsInChildren<Button>().Count(b => b.name == "Print"));
            foreach (var art in Board.GetComponentsInChildren<RawImage>())
                Assert.NotNull(art.texture, art.name);
            foreach (var label in Board.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextOverflowing, label.text);
                Assert.LessOrEqual(label.textBounds.size.y, label.rectTransform.rect.height + 2, label.text);
            }
        }

        [UnityTest]
        public IEnumerator OnlyPauseOpensItAndTheBlankBoardIsReadOnly()
        {
            _root.Episode.Begin();
            Episode.SkipOpening();
            Episode.Sim.Clock.SetSpeed(0);
            yield return Tap(Key.B);
            Assert.IsNull(Board);
            yield return Tap(Key.Escape);
            yield return new WaitForSecondsRealtime(.4f);
            yield return Capture("pause");
            Press(Entry);
            yield return null;
            CheckBoard();
            Assert.IsTrue(Shows("No threads yet"));
            yield return Tap(Key.Digit5);
            Assert.IsTrue(Shows("Peel"));
            Press(Board.GetComponentsInChildren<Button>().First(b => b.name == "Print"));
            Assert.IsTrue(Shows("Boo"));
            yield return Tap(Key.Escape);
            Assert.IsTrue(_root.Shell.PauseVisible);
            Assert.IsNull(Board);
            Assert.AreEqual(0, Episode.Steps);
            Assert.AreEqual(0, Episode.Sim.Witnesses.Beats.Count(b => b.Observed));
        }

        [UnityTest]
        public IEnumerator APlantedRumourAppearsWhenTheWrapNamesTheListener()
        {
            typeof(GameRoot).GetProperty("RunSeed").SetValue(_root, 1);
            _root.Episode.Begin();
            Episode.SkipOpening();
            var sim = Episode.Sim;
            var move = sim.Producer.Issue(ProducerMove.PlantRumour, sim.Agents[0], sim.Agents[1]);
            Assert.NotNull(move.PassedTo);
            RunTo(() => sim.Clock.GameMinutes >= EpisodeData.Minutes(Episode.Data.end) - 1);
            sim.Clock.SetSpeed(0);
            yield return Tap(Key.Escape);
            yield return Tap(Key.B);
            CheckBoard();
            Assert.IsFalse(Shows("RUMOUR"));
            Assert.IsFalse(sim.Witnesses.Beats.Any(b => b.Kind == "rumour_pass"));
            Assert.IsFalse(Board.GetComponentsInChildren<Button>().Any(b => b.name == "Told"));
            yield return Capture("before");
            Press(Control("Esc   Back"));
            yield return null;
            Assert.IsTrue(_root.Shell.PauseVisible);
            Press(_root.Shell.ResumeButton);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            yield return Ready();
            var heard = sim.Witnesses.Beats.Single(b => b.Kind == "rumour_pass");
            Assert.IsTrue(Episode.Card.Lines.Any(l => l.Text == heard.ObservedLine));
            int count = sim.Witnesses.Beats.Count, steps = Episode.Steps;
            yield return Tap(Key.Escape);
            yield return new WaitForSecondsRealtime(.4f);
            Press(Entry);
            yield return null;
            CheckBoard();
            Assert.IsTrue(Shows("RUMOUR"));
            Assert.IsTrue(Shows($"{CastNames.Of(move.A)} told {CastNames.Of(move.PassedTo)}"));
            Assert.IsTrue(Shows(heard.ObservedLine));
            yield return Capture("after");
            yield return Tap(Key.RightArrow);
            Assert.IsFalse(Shows("RUMOUR"));
            Press(Control("<  Prev"));
            Assert.IsTrue(Shows("RUMOUR"));
            yield return Tap(Key.LeftArrow);
            Assert.IsFalse(Shows("RUMOUR"));
            Press(Control("Told"));
            Assert.IsTrue(Shows("RUMOUR"));
            yield return Tap(Key.B);
            Assert.IsTrue(_root.Shell.PauseVisible);
            Assert.AreEqual(steps, Episode.Steps);
            Assert.AreEqual(count, sim.Witnesses.Beats.Count);
            Assert.AreEqual(EpisodeCardKind.Wrap, Episode.Card.Kind);
        }
    }
}
