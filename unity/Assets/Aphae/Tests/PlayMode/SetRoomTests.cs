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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>A set to play in the running game: opening it, sending people about, looking at where they end up, and taking pictures of it.</summary>
    public abstract class SetRoomTests
    {
        static readonly string[] LookKeys = { "aphae.look.studio", "aphae.look.velvet", "aphae.look.arcade", "aphae.look.pool", "aphae.look.story_room" };

        /// <summary>The set these tests are about.</summary>
        protected abstract string SetId { get; }

        string _folder;
        protected GameRoot _root;
        protected RenderTexture _target;
        protected InputTestFixture _fixture;
        protected GalleryKeyboard _keys;
        int _vsync;

        protected Camera View => _root.CameraRig.Camera;
        protected Simulation Sim => _root.ActiveSim;
        protected static PlayableSetStage Stage => Object.FindFirstObjectByType<PlayableSetStage>();

        [UnitySetUp]
        public IEnumerator Load()
        {
            foreach (string key in LookKeys)
                PlayerPrefs.DeleteKey(key);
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
        }

        // --- Setting up ---

        // The set on a 16:9 picture. Nobody decides anything unless asked to.
        protected void Open(bool quiet = true)
        {
            _root.Loop.StartRun();
            _target = new RenderTexture(1280, 720, 24);
            View.targetTexture = _target;
            var canvas = _root.Hud.Canvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = View;
            canvas.planeDistance = 0.5f;
            _root.Sets.Show(SetId, PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(SetId), 7));
            if (!quiet)
                return;
            Sim.EarlySocialHook = false;
            Sim.Brain = _ => Decision.Idle;
            foreach (var agent in Sim.Agents)
                agent.Needs.Set(NeedType.Hunger, 25f); // nobody goes off to play unless the test sends them
        }

        protected AgentSim Who(string id) => Sim.Agents.Single(a => a.Id == id);
        protected OfficeObject At(string id) => Sim.Office.Objects.Single(o => o.Id == id);
        protected AgentView ViewOf(string id) => _root.ViewOf(Who(id));

        protected static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        protected static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            for (int i = Mathf.CeilToInt(seconds * 60f); !done(); i--)
            {
                Assert.Greater(i, 0, what);
                yield return null;
            }
        }

        protected IEnumerator Use(string id, string station)
        {
            Who(id).Position = At(station).UsePoint;
            Who(id).Execute(Decision.GoTo(At(station)));
            yield return Until(() => Who(id).UsingObject == At(station), 20f, $"{id} never used {station}");
        }

        protected static Bounds BodyOf(AgentView view)
        {
            var parts = view.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            var bounds = parts[0].bounds;
            foreach (var part in parts)
                bounds.Encapsulate(part.bounds);
            return bounds;
        }

        static readonly string[] Reaching = { "Hand", "Hand.001", "Dot", "Dot.001", "Paw", "Paw.001", "Wing", "Wing.001", "Dot.009", "Dot.010" };

        // Arms and hands, which may be over a table.
        protected static bool IsReaching(MeshFilter part) =>
            Reaching.Contains(part.name) || part.transform.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith("Arm"));

        // How deep the body is in a box, going by the points of its meshes. Arms and hands are left out.
        protected static float Inside(AgentView view, Bounds box)
        {
            float deepest = 0f;
            foreach (var filter in view.GetComponentsInChildren<MeshFilter>())
            {
                if (IsReaching(filter))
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

        // --- Bodies and furniture ---

        /// <summary>All five in every place, feet on the floor or hips on the seat, the right way round and in none of the things named.</summary>
        protected IEnumerator EverybodyAtEveryStation(int atLeast, params string[] names)
        {
            Open();
            var set = _root.Sets.ActiveDefinition;
            var hard = Stage.GetComponentsInChildren<Renderer>().Where(r => names.Any(n => r.name == n || r.name.StartsWith(n + "."))).ToArray();
            Assert.GreaterOrEqual(hard.Length, atLeast, string.Join(", ", hard.Select(r => r.name)));
            foreach (var view in _root.AgentViews.ToArray())
            {
                foreach (var station in Sim.Office.Objects.Where(o => o.Suits(view.Agent)).ToArray())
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

        // --- The booth ---

        /// <summary>The close-up with the others where they would be in the way: the whole of one person, with no side in front and nobody else.</summary>
        protected IEnumerator CloseUpShowsOnly(string id, int fromCol, int fromRow, string named, Vector2? blocker = null)
        {
            Open();
            _root.CloseUp.Mode = ConfessionCamera.Always;
            var booth = At("confession_booth");
            var self = Who(id);
            var others = Sim.Agents.Where(a => a != self).ToArray();
            foreach (var other in others)
                other.Position = Sim.Space.ClearSpot(other, booth.UsePoint);
            if (blocker.HasValue) others[0].Position = blocker.Value;
            Assert.IsTrue(others.Any(a => BoothPrivacy.AreaOf(booth).Contains(a.Position)), "somebody has to be in the way for this to show anything");
            self.Position = PlayableSetDefinition.Load(SetId).CellToSim(fromCol, fromRow);
            self.Execute(Decision.GoTo(booth));
            yield return Until(() => _root.CloseUp.Active, 25f, "no close-up");
            yield return Frames(60);
            Assert.IsTrue(_root.CloseUp.Active);

            var eye = View.transform.position;
            Bounds body = BodyOf(ViewOf(id));
            var sides = Stage.transform.Find("Props").GetComponentsInChildren<Renderer>().Where(r => IsSide(r, named)).ToArray();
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
        protected IEnumerator EveryMoodFits(string named, string seat)
        {
            Open();
            Sim.Clock.SetSpeed(0);
            Bounds[] Parts(string part) => Stage.transform.Find("Props").GetComponentsInChildren<Renderer>().Where(r => r.name.Contains(part)).Select(r => r.bounds).ToArray();
            var sides = Stage.transform.Find("Props").GetComponentsInChildren<Renderer>().Where(r => IsSide(r, named)).Select(r => r.bounds).ToArray();
            float middle = Parts(named + " " + seat).Single().center.x, roof = Parts(named + " roof").Single().min.y;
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

        // Walls, and whatever hangs in the opening.
        static bool IsSide(Renderer part, string named) =>
            part.name.StartsWith(named + " drape") || part.name.StartsWith(named + " curtain left") || part.name.StartsWith(named + " curtain right") ||
            part.name == named + " left wall" || part.name == named + " right wall";

        // --- Pictures ---

        /// <summary>Frames are only taken when a folder is given.</summary>
        protected void AskForAFolder()
        {
            _folder = Environment.GetEnvironmentVariable("APHAE_SHOTS");
            if (string.IsNullOrEmpty(_folder))
                Assert.Ignore("set APHAE_SHOTS to a folder to save frames");
            Directory.CreateDirectory(_folder);
        }

        protected IEnumerator Shoot(string name)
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
            File.WriteAllBytes(Path.Combine(_folder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        protected IEnumerator Look(Vector3 focus, float yaw, float pitch, float distance)
        {
            _root.Selection.Deselect();
            _root.CameraRig.Model.SetView(yaw, pitch, distance, focus);
            _root.CameraRig.Model.Snap();
            yield return null;
        }
    }
}
