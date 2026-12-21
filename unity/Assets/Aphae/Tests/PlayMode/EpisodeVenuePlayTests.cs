using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class EpisodeVenuePlayTests : EpisodeInPlay
    {
        Button Location(string id) => _root.Shell.transform.Find("Title/Call sheet/" + id).GetComponent<Button>();

        [UnityTest, Timeout(90000)]
        public IEnumerator PickingOnlyChangesTheNextEpisode([Values("studio", "velvet", "arcade", "pool", "story_room")] string place)
        {
            yield return null;
            var before = _root.ActiveSim;
            var location = Location(place);
            var set = PlayableSetDefinition.Load(place);
            Assert.AreEqual($"{set.order}   {set.displayName}", location.GetComponentInChildren<TMPro.TMP_Text>().text);
            Press(location);
            Assert.AreSame(before, _root.ActiveSim);
            Assert.AreEqual(RunState.Title, _root.Loop.State);
            Press(_root.Shell.EpisodeButton);
            yield return Ready();
            Assert.AreEqual(place, _root.Sets.ActiveSetId);
            Assert.AreEqual(place, Episode.Data.set);
            Assert.AreSame(Episode.Sim, _root.ActiveSim);
            Assert.IsNotNull(Cards.Panel.GetComponentInChildren<RawImage>().texture);
            yield return CheckLayout();
            Episode.SkipOpening();
            if (place == "velvet") yield return RequestDuet();
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            Episode.StartCut();
            yield return Ready();
            yield return CheckLayout();
            var stills = Cards.Panel.GetComponentsInChildren<RawImage>().Where(i => i.name == "Station still").ToArray();
            Assert.AreEqual(Episode.Card.Moments.Count(m => m.Still > 0), stills.Length);
            foreach (var still in stills) Assert.IsNotNull(still.texture);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator DuetOnlyTakesLiveVelvetRequests()
        {
            _root.Episode.Begin("velvet");
            var sim = Episode.Sim;
            var ask = _root.Hud.transform.Find("DuetButton").GetComponent<Button>();
            void Blocked(string reason)
            {
                Assert.IsTrue(sim.Duet.CanAsk, reason);
                ask.onClick.Invoke(); // include a click already queued before Refresh
                Assert.IsTrue(sim.Duet.CanAsk, reason);
                ask.GetComponent<DuetButton>().Refresh();
                Assert.IsFalse(ask.gameObject.activeSelf, reason);
            }

            yield return Ready();
            Blocked("opening");
            Episode.SkipOpening();
            yield return null;
            yield return null;
            Assert.IsTrue(ask.isActiveAndEnabled);
            sim.Clock.SetSpeed(0);
            Blocked("clock paused");
            sim.Clock.SetSpeed(1);
            _root.Inspector.Show(sim.Agents[0]);
            Blocked("inspector");
            _root.Inspector.Show(null);
            _root.Producer.SetOpen(true);
            Blocked("producer");
            _root.Producer.SetOpen(false);
            _root.Loop.Pause();
            yield return new WaitForSecondsRealtime(.4f);
            Blocked("pause");
            _root.Loop.Resume();
            Blocked("menu fading");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(ask.isActiveAndEnabled);

            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice);
            Blocked("choice");
            Episode.Answer(0);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            Blocked("wrap");
            Episode.StartCut();
            Blocked("cut");
            foreach (var clip in Episode.Cut.footage.Take(3)) Episode.PickMoment(clip.id);
            Episode.ShowCut();
            yield return Ready();
            Press(Cards.Buttons[3]);
            Blocked("night");
            while (Episode.Phase == EpisodePhase.Night) yield return null;
            yield return Ready();
            Assert.AreEqual(EpisodeCardKind.LastTime, Episode.Card.Kind);
            Assert.IsNotEmpty(Episode.Reply().line);
            Blocked("screening");
            Press(Cards.Buttons[0]);
            yield return Ready();
            Assert.AreEqual(EpisodeCardKind.Week, Episode.Card.Kind);
            Blocked("week");
            Press(Cards.Buttons[2]);
            yield return null;
            yield return null;
            Assert.AreEqual(2, Episode.Sim.Clock.Day);
            Assert.AreEqual("velvet", Episode.Sim.SetId);
            Assert.IsTrue(ask.isActiveAndEnabled && ask.interactable);
            Press(ask);
            Assert.IsFalse(Episode.Sim.Duet.CanAsk);
        }

        IEnumerator RequestDuet()
        {
            var ask = _root.Hud.transform.Find("DuetButton").GetComponent<Button>();
            yield return null;
            yield return null;
            Assert.IsTrue(Episode.Sim.Duet.CanAsk);
            Assert.IsTrue(ask.isActiveAndEnabled && ask.interactable);
            Press(ask);
            Assert.IsFalse(Episode.Sim.Duet.CanAsk);
            Episode.Sim.Clock.SetSpeed(0);
        }

        [UnityTest]
        public IEnumerator KeysChooseAPlaceAndFreePlayStillStartsInTheStudio()
        {
            for (int i = 0; i < PlayableSetDefinition.EpisodeSets.Count; i++)
            {
                yield return Tap(Key.Digit1 + i);
                var selected = Location(PlayableSetDefinition.EpisodeSets[i]);
                Assert.AreEqual(Palette.WarmYellow, selected.GetComponent<Image>().color);
            }
            yield return Tap(Key.Digit4);
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.Enter);
            Assert.AreEqual("story_room", _root.Sets.ActiveSetId);
            yield return Scene();
            yield return Tap(Key.Digit2);
            Press(_root.Shell.FreePlayButton);
            Assert.AreEqual("studio", _root.Sets.ActiveSetId);
            Assert.IsFalse(_root.Episode.Running);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Pictures()
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_VENUE_SHOTS");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("Set APHAE_VENUE_SHOTS to take pictures");
            Directory.CreateDirectory(folder);
            foreach (var id in new[] { "studio", "velvet", "arcade", "pool", "story_room" })
            {
                if (id != "studio") yield return Scene();
                yield return new WaitForSecondsRealtime(0.45f);
                Press(Location(id));
                if (id == "studio") yield return Shoot("title");
                Press(_root.Shell.EpisodeButton);
                yield return Ready();
                yield return Shoot(id + "-opening");
                Episode.SkipOpening();
                if (id == "velvet")
                {
                    yield return RequestDuet();
                    RunTo(() => Episode.Sim.Duet.Singing || AtChoice());
                    if (Episode.Sim.Duet.Singing)
                    {
                        // Use the stage view and let the song play in real frames
                        // so the singers animate and earlier speech can clear.
                        _root.CameraRig.Model.SetView(0, 21, 11, new Vector3(-5.7f, 1.8f, 1.12f));
                        _root.CameraRig.Model.Snap();
                        Episode.Sim.Clock.SetSpeed(3);
                        while (Episode.Sim.Duet.Singing && Episode.Sim.Duet.Beat < 9 && Episode.Card == null)
                            yield return null;
                        Episode.Sim.Clock.SetSpeed(0);
                        yield return Shoot("velvet-stage");
                        RunTo(() => Episode.LiveExchange?.Kind == "duet" || AtChoice());
                        yield return null;
                        yield return null;
                        if (Episode.LiveExchange?.Kind == "duet")
                            yield return Tap(Key.J);
                    }
                    if (_root.RunSeed == 3) Assert.AreEqual("duet", Episode.Starred?.Kind);
                }
                RunTo(AtChoice);
                Episode.Answer(2);
                RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
                Episode.StartCut();
                yield return Ready();
                yield return Shoot(id + "-desk");
            }

            bool AtChoice() => Episode.Card?.Kind == EpisodeCardKind.Choice;

            IEnumerator Shoot(string name)
            {
                foreach (var size in new[] { new Vector2Int(1024, 768), new Vector2Int(1280, 720) })
                    yield return Take(Path.Combine(folder, $"{name}-{size.x}x{size.y}.png"), size);
            }
        }

        [UnityTest]
        public IEnumerator Locations()
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_VENUE_SHOTS");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("Set APHAE_VENUE_SHOTS for location photographs");
            Directory.CreateDirectory(folder);
            _root.Loop.StartRun();
            if (!_root.Hud.TryGetComponent<CanvasGroup>(out var hud)) hud = _root.Hud.gameObject.AddComponent<CanvasGroup>();
            yield return new WaitForSecondsRealtime(0.5f);
            foreach (var id in new[] { "studio", "velvet", "arcade", "pool", "story_room" })
            {
                _root.Sets.Activate(id);
                _root.ActiveSim.Clock.SetSpeed(0);
                hud.alpha = 0f;
                yield return new WaitForSecondsRealtime(0.25f);
                yield return Take(Path.Combine(folder, id + ".png"), new Vector2Int(1024, 768));
            }
        }
    }
}
