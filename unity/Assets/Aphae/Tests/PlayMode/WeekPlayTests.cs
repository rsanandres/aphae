using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class WeekPlayTests : EpisodeInPlay
    {
        IEnumerator Photo(string scene)
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_WEEK_SHOTS");
            if (string.IsNullOrEmpty(folder)) yield break;
            Directory.CreateDirectory(folder);
            yield return new WaitForSecondsRealtime(0.5f);
            foreach (int width in new[] { 1024, 1280 })
            {
                int height = width == 1024 ? 768 : 720;
                yield return Take(Path.Combine(folder, $"{scene}-{width}x{height}.png"), new Vector2Int(width, height));
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator FromTitleToScreening()
        {
            yield return null;
            yield return Photo("title");
            Press(_root.Shell.EpisodeButton);
            yield return Ready();
            yield return Photo("opening");
            Episode.SkipOpening();
            Episode.Sim.Clock.SetSpeed(0);
            _root.Sets.PreviewLook("Night");
            yield return Photo("night-room");
            _root.Sets.PreviewLook("Noir");
            yield return null;
            Assert.AreEqual(5, _root.Labels.GetComponentsInChildren<UnityEngine.UI.Image>().Count(i => i.name == "Name Plate"));
            yield return Photo("noir-room");
            _root.Sets.PreviewLook("Night");
            yield return null;
            Assert.IsNull(_root.Labels.transform.Find("Name Plate"));
            for (int day = 1; day <= Episode.Days; day++)
            {
                RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice || Episode.Card?.Kind == EpisodeCardKind.Wrap);
                if (Episode.Card.Kind == EpisodeCardKind.Choice) Episode.Answer(2);
                RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
                Episode.StartCut();
                foreach (var clip in Episode.Cut.footage.Take(3)) Episode.PickMoment(clip.id);
                yield return Ready();
                if (day == 1) yield return Photo("desk");
                Assert.IsEmpty(Episode.Cut.grades);
                if (day == 2) yield return Tap(Key.Enter);
                else Press(Cards.Buttons[0]);
                Assert.AreEqual(EpisodeCardKind.Night, Episode.Card.Kind);
                float until = Time.realtimeSinceStartup + 60;
                while (Episode.Phase == EpisodePhase.Night)
                {
                    Assert.Less(Time.realtimeSinceStartup, until);
                    yield return null;
                }
                Assert.IsFalse(_root.Hushed);
                Assert.AreEqual(day, Episode.Week.Count);
                Assert.AreEqual(EpisodeCardKind.LastTime, Episode.Card.Kind);
                yield return Ready();
                yield return CheckLayout();
                if (day == 3)
                {
                    Press(Cards.Buttons[0]);
                    Assert.AreEqual(EpisodeCardKind.Verdict, Episode.Card.Kind);
                }
                yield return Ready();
                yield return Photo(day == 3 ? "verdict" : "morning-" + (day + 1));
                yield return CheckLayout();
                Press(Cards.Buttons[0]);
                yield return Ready();
                Assert.AreEqual(EpisodeCardKind.Week, Episode.Card.Kind);
                yield return Photo("week-" + day);
                yield return CheckLayout();
                if (day == 3)
                {
                    Press(Cards.Buttons[0]);
                    yield return Ready();
                    Assert.AreEqual(EpisodeCardKind.Verdict, Episode.Card.Kind);
                    Press(Cards.Buttons[2]);
                    Assert.IsFalse(_root.Episode.Running);
                    Assert.IsTrue(_root.Hud.Canvas.enabled);
                    yield break;
                }
                if (day == 1) Press(Cards.Buttons[2]);
                else yield return Tap(Key.Digit4);
                Assert.AreEqual(day == 1 ? "velvet" : "pool", _root.Sets.ActiveSetId);
                Assert.AreSame(Episode.Sim, _root.ActiveSim);
                Assert.AreEqual(day + 1, Episode.Sim.Clock.Day);
                Assert.IsNull(Episode.Starred);
                Assert.IsFalse(_root.Episode.CardUp);
            }
        }
    }
}
