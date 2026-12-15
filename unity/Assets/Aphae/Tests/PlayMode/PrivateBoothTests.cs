using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>A private booth and readable bubbles, in the running game as the player sees it at 16:9.</summary>
    public class PrivateBoothTests
    {
        const string ModeKey = "aphae.confession_camera";

        GameRoot _root;
        Simulation _sim;
        RenderTexture _target;
        bool _hadMode;
        int _mode, _vsync;

        Camera View => _root.CameraRig.Camera;

        [UnitySetUp]
        public IEnumerator Load()
        {
            _hadMode = PlayerPrefs.HasKey(ModeKey);
            _mode = PlayerPrefs.GetInt(ModeKey, 0);
            _vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Time.captureDeltaTime = 1f / 60f;
            yield return SceneManager.LoadSceneAsync("Office");
            _root = Object.FindFirstObjectByType<GameRoot>();
            _target = new RenderTexture(1280, 720, 24);
            View.targetTexture = _target;
            var canvas = _root.Hud.Canvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = View;
            canvas.planeDistance = 0.5f;
            _root.Loop.StartRun();
        }

        [TearDown]
        public void Reset()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            QualitySettings.vSyncCount = _vsync;
            if (View != null)
                View.targetTexture = null;
            if (_target != null)
                _target.Release();
            if (_hadMode) PlayerPrefs.SetInt(ModeKey, _mode); else PlayerPrefs.DeleteKey(ModeKey);
        }

        // Put a set on screen from its data alone, with nobody deciding anything.
        void Show(PlayableSetDefinition set)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var sims = (Dictionary<string, Simulation>)typeof(PlayableSetController).GetField("_sims", hidden).GetValue(_root.Sets);
            sims[set.id] = PlayableSetBuilder.CreateSimulation(set, 7);
            typeof(PlayableSetController).GetField("_definition", hidden).SetValue(_root.Sets, set);
            _root.Sets.Activate(set.id);
            _sim = _root.ActiveSim;
            _sim.EarlySocialHook = false;
            _sim.Brain = _ => Decision.Idle;
        }

        static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        // --- The close-up ---

        // The booth on the right-hand wall, facing left, in a room described by nothing but data.
        static PlayableSetDefinition Sideways()
        {
            var set = PlayableSetDefinition.Load("studio");
            set.id = "sideways";
            set.blockedRects = new[] { new SetBlockedRect { minCol = 66, minRow = 16, maxCol = 74, maxRow = 24 } };
            set.walkTargets = new SetWalkTarget[0];
            set.stations = new[]
            {
                new SetStationData
                {
                    id = "diary_room", kind = OfficeObject.ConfessionBooth, approachCol = 64, approachRow = 20,
                    useWorldX = 7.75f, useWorldY = 1.05f, useWorldZ = -0.125f, facingX = -1f, facingZ = 0f,
                },
            };
            return set;
        }

        [UnityTest]
        public IEnumerator TheOthersWalkOutOfTheBoothAndNobodyElseIsInTheCloseUp([Values("studio", "sideways")] string id)
        {
            Show(id == "studio" ? PlayableSetDefinition.Load("studio") : Sideways());
            _root.CloseUp.Mode = ConfessionCamera.Always;
            var booth = _sim.Office.Objects.Single(o => o.Type == OfficeObject.ConfessionBooth);
            var alice = _sim.Agents.Single(a => a.Id == "alice");
            alice.Position = new Vector2(60f, 70f);
            // Everyone else is in front of it, or in it.
            var others = _sim.Agents.Where(a => a != alice).ToArray();
            for (int i = 0; i < others.Length; i++)
                others[i].Position = _sim.Space.ClearSpot(others[i], booth.UsePoint);
            Assert.IsTrue(others.All(a => BoothPrivacy.AreaOf(booth).Contains(a.Position)));
            alice.Execute(Decision.GoTo(booth));
            for (int i = 0; i < 60 * 20 && !_root.CloseUp.Active; i++)
                yield return null;
            Assert.IsTrue(_root.CloseUp.Active, "no close-up");

            for (int frame = 0; _root.CloseUp.Active; frame++)
            {
                foreach (var other in others)
                {
                    var view = _root.ViewOf(other);
                    Vector3 head = view.Visual.BubbleAnchor.position + Vector3.down * 0.3f;
                    foreach (float side in new[] { -0.5f, 0f, 0.5f })
                    {
                        Vector3 seen = View.WorldToViewportPoint(head + View.transform.right * side);
                        Assert.IsFalse(seen.z > 0f && seen.x > 0f && seen.x < 1f && seen.y > 0f && seen.y < 1f, $"{other.Name} is in the picture in frame {frame}");
                    }
                }
                yield return null;
            }
            Assert.AreEqual(1, _sim.Secrets.Admissions.Count);
        }

        // --- The bubbles ---

        const string Line = "I think someone left something in the microwave again.";

        // Where a bubble has always gone: over the name, and on screen.
        Vector2 Wanted(AgentView speaker, Vector2 size)
        {
            var layer = (RectTransform)_root.Bubbles.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, View.WorldToScreenPoint(speaker.Visual.BubbleAnchor.position), View, out Vector2 at);
            Vector2 half = layer.rect.size * 0.5f;
            return new Vector2(
                Mathf.Clamp(at.x, -half.x + size.x * 0.5f + 6f, half.x - size.x * 0.5f - 6f),
                Mathf.Clamp(at.y + 18f, -half.y + 34f, half.y - 24f - size.y));
        }

        static Rect RectOf(RectTransform frame) =>
            new Rect(frame.anchoredPosition - new Vector2(frame.sizeDelta.x * 0.5f, 0f), frame.sizeDelta);

        // Five people in a knot in the middle of the floor, all with something to say. The layer shows four.
        IEnumerator Knot(bool zoomedIn)
        {
            Show(PlayableSetDefinition.Load("studio"));
            _sim.Clock.SetSpeed(0);
            var middle = new Vector2(160f, 84f);
            var around = new[] { new Vector2(0f, 0f), new Vector2(15f, 3f), new Vector2(-15f, 4f), new Vector2(6f, 16f), new Vector2(-8f, -14f) };
            for (int i = 0; i < _root.AgentViews.Count; i++)
            {
                _root.AgentViews[i].Agent.Position = middle + around[i];
                _root.AgentViews[i].Snap();
            }
            if (zoomedIn)
                _root.CameraRig.Model.SetView(0f, 42f, 8f, _root.AgentViews[0].FocusPoint);
            _root.CameraRig.Model.Snap();
            yield return Frames(30);
            for (int i = 0; i < _root.AgentViews.Count; i++)
                _root.Bubbles.Show(_root.AgentViews[i], i % 2 == 0 ? Line : "I can't relax until my desk is sorted.", 60f);
            yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator FivePeopleTalkingInAKnotCanAllBeRead([Values(false, true)] bool zoomedIn)
        {
            yield return Knot(zoomedIn);
            var shown = _root.AgentViews.Where(v => _root.Bubbles.FrameFor(v) != null).ToArray();
            Assert.AreEqual(SpeechBubbleLayer.MaxBubbles, shown.Length);
            Vector2 half = ((RectTransform)_root.Bubbles.transform).rect.size * 0.5f;
            int apart = 0;
            foreach (var a in shown)
            {
                RectTransform frame = _root.Bubbles.FrameFor(a);
                Rect rect = RectOf(frame);
                Vector2 wanted = Wanted(a, frame.sizeDelta);
                if (Vector2.Distance(wanted, frame.anchoredPosition) > 1f)
                    apart++;
                Assert.Less(Vector2.Distance(wanted, frame.anchoredPosition), 150f, a.name + ": too far from its speaker");
                Assert.IsTrue(rect.xMin >= -half.x && rect.xMax <= half.x && rect.yMin >= -half.y && rect.yMax <= half.y, a.name + ": off the screen");
                foreach (var b in shown)
                {
                    if (a == b)
                        continue;
                    RectTransform other = _root.Bubbles.FrameFor(b);
                    Assert.IsFalse(rect.Overlaps(RectOf(other)), $"{a.name} covers {b.name}");
                    float side = View.WorldToScreenPoint(a.Visual.BubbleAnchor.position).x - View.WorldToScreenPoint(b.Visual.BubbleAnchor.position).x;
                    if (side > 12f) // six canvas units
                        Assert.GreaterOrEqual(frame.anchoredPosition.x - other.anchoredPosition.x, -0.1f, $"{a.name} and {b.name} have changed sides");
                }
            }
            Assert.Greater(apart, 1, "they would have covered each other");

            // Nobody moves, so nothing moves.
            var settled = shown.Select(v => _root.Bubbles.FrameFor(v).anchoredPosition).ToArray();
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                for (int k = 0; k < shown.Length; k++)
                    Assert.Less(Vector2.Distance(settled[k], _root.Bubbles.FrameFor(shown[k]).anchoredPosition), 0.05f, shown[k].name + " jitters");
            }
        }

        [UnityTest]
        public IEnumerator ABubbleByItselfIsWhereItAlwaysWas()
        {
            yield return Knot(zoomedIn: false);
            var keep = _root.AgentViews.Last(v => _root.Bubbles.FrameFor(v) != null);
            foreach (var view in _root.AgentViews)
                if (view != keep)
                    _root.Bubbles.Hide(view);
            yield return null;
            var frame = _root.Bubbles.FrameFor(keep);
            Assert.Less(Vector2.Distance(Wanted(keep, frame.sizeDelta), frame.anchoredPosition), 0.01f);
        }

        [UnityTest]
        public IEnumerator SomeoneWhoseLineIsInTheCaptionPushesNobodyAway()
        {
            yield return Knot(zoomedIn: false);
            AgentView captioned = _root.AgentViews[1], other = _root.AgentViews[2];
            foreach (var view in _root.AgentViews)
                if (view != captioned && view != other)
                    _root.Bubbles.Hide(view);
            _root.CloseUp.enabled = false; // it says who is muted, every frame
            yield return null;
            RectTransform a = _root.Bubbles.FrameFor(captioned), b = _root.Bubbles.FrameFor(other);
            bool Moved(AgentView view, RectTransform frame) => Vector2.Distance(Wanted(view, frame.sizeDelta), frame.anchoredPosition) > 1f;
            Assert.IsTrue(Moved(captioned, a) || Moved(other, b), "the two bubbles should be in each other's way");
            foreach (var (muted, left, frame) in new[] { (captioned, other, b), (other, captioned, a) })
            {
                _root.Bubbles.Muted = muted;
                yield return null;
                Assert.IsFalse(_root.Bubbles.FrameFor(muted).gameObject.activeSelf);
                Assert.IsFalse(Moved(left, frame), "pushed by a bubble that is not there");
            }
        }
    }
}
