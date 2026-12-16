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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>The Arcade in the running game: getting to it, where people stand and sit, the photo booth close-up, and what is said over a match.</summary>
    public class ArcadeRoomTests
    {
        const string ModeKey = "aphae.confession_camera";
        static readonly string[] LookKeys = { "aphae.look.studio", "aphae.look.velvet", "aphae.look.arcade" };

        GameRoot _root;
        RenderTexture _target;
        InputTestFixture _fixture;
        GalleryKeyboard _keys;
        readonly Dictionary<string, string> _looks = new Dictionary<string, string>();
        bool _hadMode;
        int _mode, _vsync;

        Camera View => _root.CameraRig.Camera;
        Simulation Sim => _root.ActiveSim;
        static PlayableSetStage Stage => Object.FindFirstObjectByType<PlayableSetStage>();

        [UnitySetUp]
        public IEnumerator Load()
        {
            _hadMode = PlayerPrefs.HasKey(ModeKey);
            _mode = PlayerPrefs.GetInt(ModeKey, 0);
            _looks.Clear();
            foreach (string key in LookKeys)
            {
                if (PlayerPrefs.HasKey(key))
                    _looks[key] = PlayerPrefs.GetString(key);
                PlayerPrefs.DeleteKey(key);
            }
            _vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Time.captureDeltaTime = 1f / 60f;
            yield return SceneManager.LoadSceneAsync("Office");
            _root = Object.FindFirstObjectByType<GameRoot>();
        }

        [TearDown]
        public void Reset()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            QualitySettings.vSyncCount = _vsync;
            if (_fixture != null)
            {
                _fixture.TearDown();
                _fixture = null;
                Object.DestroyImmediate(_keys.gameObject);
            }
            if (_root != null && View != null)
                View.targetTexture = null;
            if (_target != null)
                _target.Release();
            _target = null;
            if (_hadMode) PlayerPrefs.SetInt(ModeKey, _mode); else PlayerPrefs.DeleteKey(ModeKey);
            foreach (string key in LookKeys)
                if (_looks.TryGetValue(key, out string look)) PlayerPrefs.SetString(key, look); else PlayerPrefs.DeleteKey(key);
        }

        // --- Setting up ---

        // The Arcade on a 16:9 picture. Nobody decides anything unless asked to.
        void Open(bool quiet = true)
        {
            _root.Loop.StartRun();
            _target = new RenderTexture(1280, 720, 24);
            View.targetTexture = _target;
            var canvas = _root.Hud.Canvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = View;
            canvas.planeDistance = 0.5f;
            _root.Sets.Show("arcade", PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("arcade"), 7));
            if (!quiet)
                return;
            Sim.EarlySocialHook = false;
            Sim.Brain = _ => Decision.Idle;
            foreach (var agent in Sim.Agents)
                agent.Needs.Set(NeedType.Hunger, 25f); // nobody goes over to the hockey table unless the test sends them
        }

        AgentSim Who(string id) => Sim.Agents.Single(a => a.Id == id);
        OfficeObject At(string id) => Sim.Office.Objects.Single(o => o.Id == id);
        AgentView ViewOf(string id) => _root.ViewOf(Who(id));

        static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            for (int i = Mathf.CeilToInt(seconds * 60f); !done(); i--)
            {
                Assert.Greater(i, 0, what);
                yield return null;
            }
        }

        IEnumerator Use(string id, string station)
        {
            Who(id).Position = At(station).UsePoint;
            Who(id).Execute(Decision.GoTo(At(station)));
            yield return Until(() => Who(id).UsingObject == At(station), 4f, $"{id} never used {station}");
        }

        static Bounds BodyOf(AgentView view)
        {
            var parts = view.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            var bounds = parts[0].bounds;
            foreach (var part in parts)
                bounds.Encapsulate(part.bounds);
            return bounds;
        }

        static readonly string[] Reaching = { "Hand", "Hand.001", "Dot", "Dot.001", "Paw", "Paw.001", "Wing", "Wing.001", "Dot.009", "Dot.010" };

        // How deep the body is in a box, going by the points of its meshes. Arms and hands are left out.
        static float Inside(AgentView view, Bounds box)
        {
            float deepest = 0f;
            foreach (var filter in view.GetComponentsInChildren<MeshFilter>())
            {
                if (Reaching.Contains(filter.name) || filter.transform.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith("Arm")))
                    continue;
                Assert.IsTrue(filter.sharedMesh.isReadable, filter.name);
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    Vector3 p = filter.transform.TransformPoint(vertex);
                    if (box.Contains(p))
                        deepest = Mathf.Max(deepest, Mathf.Min(Mathf.Min(p.x - box.min.x, box.max.x - p.x), Mathf.Min(p.z - box.min.z, box.max.z - p.z)));
                }
            }
            return deepest;
        }

        // --- Getting there ---

        [UnityTest]
        public IEnumerator TheSetButtonAndOGoRoundEverySet([Values("button", "O")] string way)
        {
            _root.Loop.StartRun();
            if (way == "O")
            {
                _fixture = new InputTestFixture();
                _fixture.Setup();
                _keys = new GameObject("Test Keyboard").AddComponent<GalleryKeyboard>();
                _keys.Device = InputSystem.AddDevice<Keyboard>();
                yield return null;
            }
            var button = _root.Hud.transform.Find("SetButton").GetComponent<Button>();
            var visited = new List<string> { _root.Sets.ActiveSetId };
            for (int i = 0; i < 4; i++)
            {
                if (way == "button")
                    button.onClick.Invoke();
                else
                    _keys.State = new KeyboardState(Key.O);
                yield return null;
                if (way == "O")
                    _keys.State = new KeyboardState();
                yield return null;
                visited.Add(_root.Sets.ActiveSetId);
                Assert.AreEqual(_root.Sets.IsOffice ? 3 : 5, _root.AgentViews.Count, visited.Last());
            }
            CollectionAssert.AreEqual(new[] { "studio", "velvet", "arcade", "office", "studio" }, visited);
        }

        [UnityTest]
        public IEnumerator TheEpisodeOpensInTheStudioEvenFromTheArcade()
        {
            _root.Sets.Activate("arcade");
            yield return null;
            _root.Episode.Begin();
            yield return null;
            Assert.IsTrue(_root.Episode.Running);
            Assert.AreEqual("studio", _root.Sets.ActiveSetId);
            Assert.IsNull(_root.ActiveSim.Activities, "nothing of the Arcade comes along");
            _root.Sets.Toggle();
            Assert.AreEqual("studio", _root.Sets.ActiveSetId);
        }

        /// <summary>A match left running when another set comes on goes on from where it was.</summary>
        [UnityTest]
        public IEnumerator AMatchIsStillOnAfterAVisitToAnotherSet()
        {
            Open();
            var sim = Sim;
            yield return Use("alice", "air_hockey_left");
            yield return Use("bob", "air_hockey_right");
            yield return Frames(120);
            float at = sim.Clock.GameMinutes;
            _root.Sets.Activate("velvet");
            yield return Frames(60);
            Assert.AreEqual(at, sim.Clock.GameMinutes, 0.001f, "nobody plays while the player is elsewhere");
            _root.Sets.Activate("arcade");
            Assert.AreSame(sim, Sim);
            Assert.AreSame(At("air_hockey_left"), Who("alice").UsingObject);
            yield return Until(() => sim.Activities.MatchesCompleted == 1, 15f, "the match never ended");
            yield return null;
            Assert.IsNotNull(_root.Bubbles.FrameFor(ViewOf("alice")), "and what they say about it is seen");
        }

        // --- Bodies and furniture ---

        [UnityTest, Timeout(600000)]
        public IEnumerator EverybodyStandsOrSitsProperlyAtEveryStation()
        {
            Open();
            var set = _root.Sets.ActiveDefinition;
            // What somebody playing or buying a snack could stand in. Hands may reach over it.
            var names = new[] { "Joystick panel", "Bumper", "Low return", "Cap", "Snack bar body" };
            var hard = Stage.GetComponentsInChildren<Renderer>().Where(r => names.Any(n => r.name == n || r.name.StartsWith(n + "."))).ToArray();
            Assert.GreaterOrEqual(hard.Length, 5 + 2 + 1 + 1 + 1, string.Join(", ", hard.Select(r => r.name)));
            foreach (var view in _root.AgentViews.ToArray())
            {
                foreach (var station in Sim.Office.Objects.ToArray())
                {
                    string what = $"{view.Agent.Id} at {station.Id}";
                    yield return Use(view.Agent.Id, station.Id);
                    yield return Frames(40);
                    Assert.IsTrue(Stage.TryGetUsePose(station, out Vector3 at, out Vector3 forward, out CharacterPose pose));
                    Assert.AreEqual(set.FindStation(station.Id).pose, pose.ToString(), what);
                    Assert.Greater(Vector3.Dot(view.transform.forward, forward), 0.98f, what + " faces the wrong way");
                    Bounds body = BodyOf(view);
                    if (!pose.IsSeated())
                    {
                        float floor = set.FindStation(station.Id).useWorldY;
                        Assert.Greater(body.min.y, floor - 0.12f, what + ": feet through the floor");
                        if (view.Agent.Id != "alice") // Boo floats
                            Assert.Less(body.min.y, floor + 0.15f, what + ": feet off the floor");
                    }
                    Assert.Greater(body.max.y, at.y + 1f, what + " has sunk into the seat");
                    foreach (var thing in hard)
                        Assert.Less(Inside(view, thing.bounds), 0.04f, $"{what} stands in {thing.name}");
                    view.Agent.Execute(Decision.Idle);
                    yield return null;
                }
            }
        }

        // --- The photo booth ---

        [UnityTest, Timeout(600000)]
        public IEnumerator ThePhotoBoothCloseUpShowsTheWholeOfThemAndNobodyElse([ValueSource(typeof(PersonalityProfile), nameof(PersonalityProfile.CastIds))] string id)
        {
            Open();
            _root.CloseUp.Mode = ConfessionCamera.Always;
            var booth = At("confession_booth");
            var self = Who(id);
            var others = Sim.Agents.Where(a => a != self).ToArray();
            foreach (var other in others)
                other.Position = Sim.Space.ClearSpot(other, booth.UsePoint);
            Assert.IsTrue(others.Any(a => BoothPrivacy.AreaOf(booth).Contains(a.Position)), "somebody has to be in the way for this to show anything");
            self.Position = PlayableSetDefinition.Load("arcade").CellToSim(47, 17);
            self.Execute(Decision.GoTo(booth));
            yield return Until(() => _root.CloseUp.Active, 25f, "no close-up");
            yield return Frames(60);
            Assert.IsTrue(_root.CloseUp.Active);

            var eye = View.transform.position;
            Bounds body = BodyOf(ViewOf(id));
            var sides = Stage.transform.Find("Props").GetComponentsInChildren<Renderer>().Where(r => r.name.Contains("drape") || r.name.Contains("wall")).ToArray();
            Assert.AreEqual(6, sides.Length);
            foreach (var side in sides)
            {
                Assert.IsTrue(side.bounds.min.x > body.max.x || side.bounds.max.x < body.min.x, $"{side.name} cuts into {id}");
                if (!side.enabled || side.forceRenderingOff)
                    continue;
                foreach (float x in new[] { body.min.x, body.max.x })
                {
                    var edge = new Vector3(x, body.center.y, body.center.z);
                    var ray = new Ray(eye, edge - eye);
                    Assert.IsFalse(side.bounds.IntersectRay(ray, out float hit) && hit < (edge - eye).magnitude, $"{side.name} is in front of {id}");
                }
            }
            foreach (var other in others)
            {
                Bounds there = BodyOf(_root.ViewOf(other));
                var planes = GeometryUtility.CalculateFrustumPlanes(View);
                Assert.IsFalse(GeometryUtility.TestPlanesAABB(planes, there) && there.center.z > eye.z, $"{other.Id} is in the picture");
            }
        }

        /// <summary>Moods move the arms, and a nervous Boo is the widest anybody gets.</summary>
        [UnityTest]
        public IEnumerator EveryMoodFitsInTheBooth()
        {
            Open();
            Sim.Clock.SetSpeed(0);
            Bounds[] Parts(string named) => Stage.transform.Find("Props").GetComponentsInChildren<Renderer>().Where(r => r.name.Contains(named)).Select(r => r.bounds).ToArray();
            var sides = Parts("drape").Concat(Parts("left wall")).Concat(Parts("right wall")).ToArray();
            float middle = Parts("stool seat").Single().center.x, roof = Parts("booth roof").Single().min.y;
            float left = sides.Where(b => b.center.x < middle).Max(b => b.max.x), right = sides.Where(b => b.center.x > middle).Min(b => b.min.x);
            Assert.IsTrue(Stage.TryGetUsePose(At("confession_booth"), out Vector3 at, out Vector3 forward, out CharacterPose pose));
            foreach (var view in _root.AgentViews)
            {
                view.enabled = false;
                var actor = (VelvetCharacter)view.Visual;
                view.transform.SetPositionAndRotation(at - Vector3.up * (actor.HipHeight * view.transform.lossyScale.y), Quaternion.LookRotation(forward));
                foreach (VelvetMood mood in Enum.GetValues(typeof(VelvetMood)))
                {
                    foreach (bool speaking in new[] { false, true })
                    {
                        actor.SetPose(pose);
                        actor.SetMood(mood);
                        actor.SetSpeaking(speaking);
                        var body = new Bounds();
                        for (int i = 0; i < 180; i++)
                        {
                            actor.Tick(1f / 60f, 1f / 60f);
                            if (i == 60)
                                body = BodyOf(view);
                            else if (i > 60)
                                body.Encapsulate(BodyOf(view));
                        }
                        string what = $"{view.Agent.Id}, {mood}{(speaking ? ", speaking" : "")}";
                        Assert.Greater(body.min.x, left, what + ": through one side");
                        Assert.Less(body.max.x, right, what + ": through the other side");
                        Assert.Less(body.max.y, roof, what + ": through the roof");
                    }
                }
                view.enabled = true;
            }
            yield return null;
        }

        // --- Over the hockey table ---

        static Rect RectOf(RectTransform frame) =>
            new Rect(frame.anchoredPosition - new Vector2(frame.sizeDelta.x * 0.5f, 0f), frame.sizeDelta);

        [UnityTest]
        public IEnumerator BothPlayersHaveABubbleAfterAMatchAndBothCanBeRead()
        {
            Open();
            string won = null, lost = null;
            var said = new Dictionary<string, string>();
            Sim.Activities.MatchFinished += (w, l, _) => { won = w.Id; lost = l.Id; };
            Sim.Activities.Remarked += (who, line, _) => said[who.Id] = line;
            yield return Use("alice", "air_hockey_left");
            yield return Use("bob", "air_hockey_right");
            yield return Until(() => won != null, 15f, "the match never ended");
            yield return Frames(3);
            RectTransform a = _root.Bubbles.FrameFor(ViewOf(won)), b = _root.Bubbles.FrameFor(ViewOf(lost));
            Assert.IsNotNull(a, "the winner says nothing");
            Assert.IsNotNull(b, "the loser says nothing");
            Assert.IsFalse(RectOf(a).Overlaps(RectOf(b)), "one covers the other");
            Assert.AreEqual(said[won], _root.Bubbles.TextFor(Who(won).Name));
            Assert.AreEqual(said[lost], _root.Bubbles.TextFor(Who(lost).Name));
            StringAssert.DoesNotMatch("Alice|Bob", said[won] + said[lost]);
            Vector2 half = ((RectTransform)_root.Bubbles.transform).rect.size * 0.5f;
            foreach (var rect in new[] { RectOf(a), RectOf(b) })
                Assert.IsTrue(rect.xMin >= -half.x && rect.xMax <= half.x && rect.yMin >= -half.y && rect.yMax <= half.y, "off the screen");
        }

        [UnityTest]
        public IEnumerator WhoeverWaitedForNothingSaysSo()
        {
            Open();
            yield return Use("alice", "air_hockey_left");
            yield return Until(() => Sim.Activities.MatchesTimedOut == 1, 20f, "still waiting");
            yield return Frames(2);
            Assert.IsNotNull(_root.Bubbles.FrameFor(ViewOf("alice")));
            Assert.IsNull(Who("alice").UsingObject);
        }

        // --- Pictures to look at, only when a folder is given ---

        [UnityTest, Timeout(600000)]
        public IEnumerator TakeArcadeFrames()
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_SHOTS");
            if (string.IsNullOrEmpty(folder))
                Assert.Ignore("set APHAE_SHOTS to a folder to save frames");
            Directory.CreateDirectory(folder);
            Open();
            var model = _root.CameraRig.Model;

            IEnumerator Shoot(string name)
            {
                yield return Frames(3); // a canvas drawn by the camera is laid out a frame behind a cut
                if (!_target.IsCreated())
                    _target.Create();
                RenderPipeline.SubmitRenderRequest(View, new UniversalRenderPipeline.SingleCameraRequest { destination = _target });
                var active = RenderTexture.active;
                RenderTexture.active = _target;
                var picture = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
                picture.Apply();
                RenderTexture.active = active;
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
                Object.Destroy(picture);
            }

            IEnumerator Look(Vector3 focus, float yaw, float pitch, float distance)
            {
                _root.Selection.Deselect();
                model.SetView(yaw, pitch, distance, focus);
                model.Snap();
                yield return null;
            }

            void Clear()
            {
                int i = 0;
                foreach (var agent in Sim.Agents)
                {
                    agent.Execute(Decision.Idle);
                    agent.Position = PlayableSetDefinition.Load("arcade").CellToSim(28 + 5 * i++, 36);
                    _root.Bubbles.Hide(_root.ViewOf(agent));
                }
            }

            // A cabinet with somebody watching, who walks over by themselves.
            Clear();
            yield return Use("clara", "cabinet_3");
            foreach (var need in NeedTypes.Core)
                Who("emma").Needs.Set(need, 95f);
            Who("emma").Position = Sim.Space.ClearSpot(Who("emma"), Who("clara").Position + new Vector2(20f, 8f));
            yield return Until(() => Sim.Activities.CabinetComments > 0, 5f, "nobody watched");
            yield return Frames(30); // the picture catches up with where they stand
            yield return Look(ViewOf("clara").FocusPoint, 35f, 24f, 8f);
            yield return Shoot("cabinet");

            Clear();
            yield return Use("alice", "air_hockey_left");
            yield return Use("dave", "air_hockey_right");
            yield return Frames(120);
            yield return Look((ViewOf("alice").FocusPoint + ViewOf("dave").FocusPoint) / 2f, 0f, 35f, 13f);
            yield return Shoot("hockey-playing");
            yield return Until(() => Sim.Activities.MatchesCompleted == 1, 15f, "the match never ended");
            yield return Frames(15);
            yield return Shoot("hockey-after");

            Clear();
            yield return Use("clara", "dance_1");
            yield return Use("emma", "dance_2");
            yield return Use("bob", "dance_3");
            yield return Use("alice", "dance_4");
            yield return Look((ViewOf("clara").FocusPoint + ViewOf("alice").FocusPoint) / 2f, 0f, 30f, 11f);
            for (int i = 0; i < 3; i++)
            {
                yield return Frames(50);
                yield return Shoot("dance-" + i);
            }

            Clear();
            yield return Use("dave", "snack_bar");
            yield return Frames(40);
            yield return Look(ViewOf("dave").FocusPoint, 20f, 25f, 8f);
            yield return Shoot("snack-bar");

            Clear();
            yield return Use("alice", "lounge_left");
            yield return Use("emma", "lounge_center");
            yield return Use("clara", "lounge_right");
            yield return Use("dave", "pouf_left");
            yield return Use("bob", "pouf_right");
            yield return Frames(40);
            yield return Look(ViewOf("emma").FocusPoint, 0f, 35f, 11f);
            yield return Shoot("lounge");

            Clear();
            _root.CloseUp.Mode = ConfessionCamera.Always;
            Who("alice").Execute(Decision.GoTo(At("confession_booth")));
            yield return Until(() => _root.CloseUp.Active, 40f, "no close-up");
            yield return Frames(90);
            yield return Shoot("booth-boo");
            _root.CloseUp.Mode = ConfessionCamera.Never;
            yield return Until(() => !_root.CloseUp.Active, 60f, "still in the close-up");
            yield return Look(ViewOf("alice").FocusPoint, 0f, 25f, 10f);
            yield return Shoot("booth-outside");
            yield return Until(() => Who("alice").UsingObject == null, 40f, "");

            // Everybody as they please, at the view the set opens with.
            Open(quiet: false);
            _root.CloseUp.Mode = ConfessionCamera.Never;
            for (int i = 0; i < 6; i++)
            {
                Sim.Clock.SetSpeed(3);
                yield return Frames(60 * 12);
                Sim.Clock.SetSpeed(1);
                _root.Sets.ApplySavedView(true);
                yield return Shoot("room-" + i);
            }
            _root.Sets.SelectLook("Paper");
            yield return Frames(5);
            yield return Shoot("room-paper");
        }
    }
}
