using System.IO;
using System.Linq;
using Aphae.Core;
using Aphae.EditorTools;
using Aphae.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Aphae.Tests
{
    public class VelvetTests
    {
        GameObject _root;
        [SetUp] public void Setup() => _root = new GameObject("Velvet test");
        [TearDown] public void Cleanup() => Object.DestroyImmediate(_root);
        static string[] FaceParts(string id) => id switch
        {
            "alice" => new[]{"Eye.006","Eye.007","Mouth"},
            "bob" => new[]{"Head.001","Beak","Shades"},
            "clara" => new[]{"Eye","Eye.001","Dot.004","Dot.006"},
            "dave" => new[]{"Skull","Ear","Ear.001","Eye.002","Eye.003","Pupil","Pupil.001","Frown","Frown.001","Muzzle","Muzzle.001"},
            "emma" => new[]{"Eye.004","Eye.005","Pupil.002","Pupil.003","Gasp"},
            _ => System.Array.Empty<string>()
        };
        VelvetCharacter Actor(string id)
        {
            var library = AssetDatabase.LoadAssetAtPath<VisualLibrary>("Assets/Settings/VisualLibrary.asset");
            var prefab = library.Find("agent/" + id);
            Assert.IsNotNull(prefab, id);
            return VelvetCharacter.Create(_root.transform, prefab, id);
        }
        [TestCase(1)][TestCase(2)][TestCase(3)]
        public void GaitKeepsReadableSwingAtEveryGameSpeed(int speed)
        {
            foreach(string id in new[]{"clara","bob","emma"})
            {
                var actor=Actor(id);
                var leg=actor.GetComponentsInChildren<Transform>().Single(t=>t.name=="LegLeft");
                actor.SetPose(CharacterPose.Walk); actor.SetLocomotion(1);
                float min=180,max=-180;
                for(int i=0;i<240;i++)
                {
                    actor.Tick(speed/60f,1f/60);
                    if(i<60) continue;
                    float angle=Mathf.DeltaAngle(0,leg.localEulerAngles.x);
                    min=Mathf.Min(min,angle); max=Mathf.Max(max,angle);
                }
                Assert.Greater(max-min,18,id+" loses its gait at "+speed+"x");
            }
        }

        [TestCase("clara","Eye","Dot.004")][TestCase("dave","Eye.002","Pupil")]
        [TestCase("emma","Eye.004","Pupil.002")]
        public void PupilsBlinkWithTheirWhites(string id,string whiteName,string pupilName)
        {
            var actor=Actor(id);
            var parts=actor.GetComponentsInChildren<Transform>();
            var white=parts.Single(t=>t.name==whiteName); var pupil=parts.Single(t=>t.name==pupilName);
            float whiteRest=white.localScale.y,pupilRest=pupil.localScale.y,min=1;
            for(int i=0;i<300;i++)
            {
                actor.Tick(1f/60,1f/60);
                float factor=white.localScale.y/whiteRest;
                min=Mathf.Min(min,factor);
                Assert.That(pupil.localScale.y/pupilRest,Is.EqualTo(factor).Within(.001f));
            }
            Assert.Less(min,.5f,"the sample must include a blink");
        }

        [TestCase("alice")][TestCase("bob")][TestCase("clara")][TestCase("dave")][TestCase("emma")]
        public void CornerGesturesKeepEachHandOnItsOwnSide(string id)
        {
            var actor = Actor(id);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            var gesture = typeof(VelvetCharacter).GetField("GestureNow", flags);
            var begin = typeof(VelvetCharacter).GetMethod("BeginCornerFrame", flags);
            begin.Invoke(actor, new object[] { true });
            Assert.IsTrue(actor.Speaking);
            gesture.SetValue(actor, System.Enum.Parse(gesture.FieldType, "Reach"));
            for (int i = 0; i < 12; i++) actor.Tick(.04f, 1f / 12);
            var parts = actor.GetComponentsInChildren<Transform>();
            float Side(Vector3 point) => actor.transform.InverseTransformPoint(point).x;
            Assert.Greater(Side(parts.Single(t => t.name == "ArmLeft").position) * Side(actor.LeftHandPoint), 0);
            Assert.Greater(Side(parts.Single(t => t.name == "ArmRight").position) * Side(actor.RightHandPoint), 0);
            begin.Invoke(actor, new object[] { false });
            Assert.IsFalse(actor.Speaking);
        }

        [Test] public void MonaSpeaksWithBothMuzzleHalves()
        {
            var actor=Actor("dave");
            var parts=actor.GetComponentsInChildren<Transform>();
            var left=parts.Single(t=>t.name=="Muzzle"); var right=parts.Single(t=>t.name=="Muzzle.001");
            var leftRest=left.localScale; var rightRest=right.localScale;
            actor.SetSpeaking(true); actor.SetMood(VelvetMood.Nervous);
            for(int i=0;i<90;i++)
            {
                actor.Tick(1f/60,1f/60);
                Assert.That(right.localScale.y/rightRest.y,Is.EqualTo(left.localScale.y/leftRest.y).Within(.001f));
            }
        }
        [TestCase("alice", "Boo")][TestCase("bob", "Dot")][TestCase("clara", "Pip")]
        [TestCase("dave", "Mona")][TestCase("emma", "Peel")]
        public void OriginalCastHasIndependentPartsAndHeadClearance(string id, string model)
        {
            var actor = Actor(id);
            Assert.AreEqual(model, VelvetCharacter.ModelFor(id));
            Assert.IsEmpty(actor.GetComponentsInChildren<Animator>());
            var parts = actor.GetComponentsInChildren<Transform>();
            var head = parts.Single(t => t.name == "Head");
            Assert.AreEqual("Body", head.parent.name, "the Head pivot, not a mesh that shares the name");
            if (id == "alice") Assert.IsFalse(parts.Any(t => t.name == "Dot.011"), "Boo's inner shell stays gone");
            foreach (string face in FaceParts(id))
            {
                var part = parts.Single(t => t.name == face);
                Assert.IsTrue(part != head && part.IsChildOf(head), face + " must move with the head");
            }
            foreach (string name in new[]{"Body", "Head", "ArmLeft", "ArmRight", "HipAnchor", "BubbleAnchor"})
                Assert.IsTrue(parts.Any(t => t.name == name), name);
            var renderers = actor.GetComponentsInChildren<Renderer>();
            Assert.Greater(renderers.Length, 5);
            foreach (var mesh in actor.GetComponentsInChildren<MeshFilter>())
            {
                var vertices = mesh.sharedMesh.vertices;
                Vector3 centre = Vector3.zero;
                foreach (var v in vertices) centre += v;
                // Triangulation duplicates vertices nonuniformly; allow 3 cm, not a foot-level origin.
                Assert.Less((centre / vertices.Length).magnitude, .03f, mesh.name + " needs a local deformation origin");
            }
            float top = renderers.Max(r => r.bounds.max.y);
            float bottom = renderers.Min(r => r.bounds.min.y);
            Assert.That(top - bottom, Is.InRange(1.10f, 1.20f));
            Assert.That(bottom, Is.EqualTo(0).Within(.02f));
            Assert.Greater(actor.BubbleAnchor.position.y, top);
        }
        [TestCase("alice")][TestCase("bob")][TestCase("clara")][TestCase("dave")][TestCase("emma")]
        public void EveryActorMovesWalksSitsAndEmotesWithoutChangingIdentity(string id)
        {
            var actor = Actor(id);
            var arm = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "ArmRight");
            actor.SetPose(CharacterPose.Walk); actor.SetLocomotion(1);
            for (int i=0;i<30;i++) actor.Tick(1f/60,1f/60);
            Quaternion first = arm.localRotation;
            float swing = 0;
            for (int i=0;i<90;i++)
            {
                actor.Tick(1f/60,1f/60);
                swing = Mathf.Max(swing,Quaternion.Angle(first,arm.localRotation));
            }
            Assert.Greater(swing, 5, "sample the cycle so equal phases cannot alias the motion");
            actor.SetPose(CharacterPose.Sit); actor.SetLocomotion(0);
            for (int i=0;i<60;i++) actor.Tick(1f/60,1f/60);
            var poses = new System.Collections.Generic.List<Quaternion>();
            foreach (VelvetMood mood in System.Enum.GetValues(typeof(VelvetMood)))
            {
                actor.SetMood(mood);
                for (int i=0;i<60;i++) actor.Tick(1f/60,1f/60);
                poses.Add(arm.localRotation);
            }
            for (int i=0;i<poses.Count;i++) for (int j=i+1;j<poses.Count;j++)
                Assert.Greater(Quaternion.Angle(poses[i],poses[j]), 8, "moods must differ by more than one degree of arm");
            Assert.AreEqual(id, actor.AgentId);
            actor.SetSpeaking(true); Assert.IsTrue(actor.Speaking);
            actor.SetSpeaking(false); Assert.IsFalse(actor.Speaking);
        }
        [TestCase("alice")][TestCase("bob")][TestCase("clara")][TestCase("dave")][TestCase("emma")]
        public void SeatAndPerformanceTransitionsKeepSpeechAnchored(string id)
        {
            var actor = Actor(id);
            actor.transform.localScale = Vector3.one * 2;
            Vector3 anchor = actor.BubbleAnchor.position;
            var arm = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "ArmRight");
            var poses = new[]{CharacterPose.Walk, CharacterPose.Sit, CharacterPose.Type, CharacterPose.Perch, CharacterPose.Play, CharacterPose.Sing, CharacterPose.Idle};
            Quaternion piano = Quaternion.identity, singing = Quaternion.identity;
            foreach (var pose in poses)
            {
                actor.SetPose(pose); actor.SetLocomotion(pose == CharacterPose.Walk ? 1 : 0);
                actor.SetSpeaking(true);
                for (int i=0;i<90;i++) actor.Tick(1f/60,1f/60);
                Assert.Less(Vector3.Distance(anchor,actor.BubbleAnchor.position),.001f,pose.ToString());
                Assert.AreEqual(Vector3.zero,actor.Root.localPosition,"pose must not move the simulation root");
                if(pose == CharacterPose.Play) piano = arm.localRotation;
                if(pose == CharacterPose.Sing) singing = arm.localRotation;
            }
            Assert.Greater(Quaternion.Angle(piano,singing),10,"piano and singing need different gestures");
        }
        [TestCase("alice")][TestCase("bob")][TestCase("clara")][TestCase("dave")][TestCase("emma")]
        public void AWhisperLeansThemInWhileTheyStandStill(string id)
        {
            var actor = Actor(id);
            actor.SetMood(VelvetMood.Annoyed);
            var body = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Body");
            float Pitch(Transform part)
            {
                float x = part.localEulerAngles.x;
                return x > 180f ? x - 360f : x;
            }
            actor.SetPose(CharacterPose.Idle);
            for (int i = 0; i < 45; i++) actor.Tick(1f / 60f, 1f / 60f);
            float upright = Pitch(body);
            float stood = body.localPosition.z;
            var head = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Head");
            var mouth = actor.GetComponentsInChildren<Renderer>().Single(r => r.name == VelvetCharacter.MouthPart(id));
            actor.SetWhispering(true);
            for (int i = 0; i < 90; i++) actor.Tick(1f / 60f, 1f / 60f);
            Assert.That(Pitch(body) - upright, Is.InRange(6f, 14f), id);
            Assert.Less(body.localPosition.z, stood - 0.08f, id);
            Vector3 at = mouth.bounds.center;
            float scale = Mathf.Max(0.01f, actor.transform.lossyScale.y);
            Vector3 hand = actor.RightHandPoint;
            Vector3 from = (hand - at) / scale;
            float ahead = Vector3.Dot(from, actor.transform.forward);
            float side = Vector3.Dot(from, actor.transform.right);
            Assert.Less(side, -0.02f, id + " hand on the arm's side");
            Assert.Greater(Vector3.Distance(hand, head.position), Vector3.Distance(hand, at), id + " not the neck pivot");
            if (id == "alice")
            {
                Assert.Less(side, -0.20f, "Boo's hand sits further aside");
                Assert.Less(ahead, -0.02f, "Boo's hand sits back from the mouth");
                Assert.Less(from.magnitude, 0.36f, "Boo's hand stays near the mouth");
            }
            else
            {
                Assert.Less(from.magnitude, 0.16f, id + " hand by the mouth");
                Assert.Greater(ahead, 0.015f, id + " hand in front of the mouth");
            }
            actor.SetPose(CharacterPose.Walk);
            for (int i = 0; i < 45; i++) actor.Tick(1f / 60f, 1f / 60f);
            Assert.Less(Mathf.Abs(Pitch(body) - upright), 8f, id + " leaned in while walking");
            Assert.Greater(body.localPosition.z, stood - 0.04f, id);
        }
        [Test]
        public void AWhisperLeavesAGapBetweenFacesAtTalkingDistance()
        {
            // Studio episodes stand Config.TalkDistance pixels apart, 16 pixels to a world unit, at scale 1.45.
            float apart = Config.TalkDistance / 16f;
            string[] ids = { "alice", "bob", "clara", "dave", "emma" };
            string[] torso = { "Sheet", "Tux", "Apron", "Coat", "Banana" };
            for (int i = 0; i < ids.Length; i++)
            for (int j = i + 1; j < ids.Length; j++)
            {
                var left = Actor(ids[i]);
                var right = Actor(ids[j]);
                left.transform.localScale = right.transform.localScale = Vector3.one * 1.45f;
                left.transform.position = Vector3.zero;
                right.transform.position = new Vector3(apart, 0f, 0f);
                left.transform.rotation = Quaternion.LookRotation(Vector3.right);
                right.transform.rotation = Quaternion.LookRotation(Vector3.left);
                left.LookAt(right.transform.position);
                right.LookAt(left.transform.position);
                left.SetMood(VelvetMood.Annoyed);
                right.SetMood(VelvetMood.Annoyed);
                left.SetPose(CharacterPose.Idle);
                right.SetPose(CharacterPose.Idle);
                float minimum = float.PositiveInfinity;
                left.SetWhispering(true);
                right.SetWhispering(true);
                for (int n = 0; n < 90; n++)
                {
                    left.Tick(1f / 60f, 1f / 60f);
                    right.Tick(1f / 60f, 1f / 60f);
                    if (i == 0 && j == 1)
                    {
                        float clearance = HandFaceGap(left, right) / left.transform.lossyScale.y;
                        Assert.Greater(clearance, .14f, $"Boo to Dot, frame {n}");
                        minimum = Mathf.Min(minimum, clearance);
                    }
                }
                if (i == 0 && j == 1) TestContext.WriteLine($"Minimum Boo to Dot over 90 frames: {minimum:F5}");
                Assert.AreEqual(Vector3.zero, left.Root.position, ids[i]);
                Assert.AreEqual(new Vector3(apart, 0f, 0f), right.Root.position, ids[j]);
                float gap = Front(right, torso, -1f) - Front(left, torso, 1f);
                // Boo and Dot just touch. The old lean went through by about a fifth of a metre.
                Assert.Greater(gap, -0.06f, ids[i] + " " + ids[j]);
                var leftMouth = MouthCenter(left);
                var rightMouth = MouthCenter(right);
                // Boo's hand sits far enough aside that a neighbour's mouth can be nearer than her own. The mesh gap below is what keeps it off the face.
                if (ids[i] != "alice")
                    Assert.Less(Vector3.Distance(left.RightHandPoint, leftMouth), Vector3.Distance(left.RightHandPoint, rightMouth), ids[i]);
                if (ids[j] != "alice")
                    Assert.Less(Vector3.Distance(right.RightHandPoint, rightMouth), Vector3.Distance(right.RightHandPoint, leftMouth), ids[j]);
                float scale = left.transform.lossyScale.y;
                float leftGap = HandFaceGap(left, right) / scale;
                float rightGap = HandFaceGap(right, left) / scale;
                TestContext.WriteLine($"HANDGAP {ids[i]} {leftGap:F3} {ids[j]} {rightGap:F3}");
                Assert.Greater(leftGap, 0.02f, ids[i] + " hand off " + ids[j]);
                Assert.Greater(rightGap, 0.02f, ids[j] + " hand off " + ids[i]);
                if (ids[i] == "bob" && ids[j] == "dave") SavePair("whisper-dot-mona.png", left, right);
                if (ids[i] == "alice" && ids[j] == "clara") SavePair("whisper-boo-pip.png", left, right);
                if (ids[i] == "alice" && ids[j] == "bob") SavePair("whisper-boo-dot.png", left, right, 0.8f, 0.9f);
                Object.DestroyImmediate(left.gameObject);
                Object.DestroyImmediate(right.gameObject);
            }
        }
        static float Front(VelvetCharacter actor, string[] torso, float side)
        {
            var head = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Head");
            float mouthY = MouthCenter(actor).y;
            float band = 0.12f * Mathf.Max(0.01f, actor.transform.lossyScale.y);
            float best = side > 0f ? float.NegativeInfinity : float.PositiveInfinity;
            bool any = false;
            foreach (var renderer in actor.GetComponentsInChildren<Renderer>())
            {
                bool onHead = renderer.transform != head && renderer.transform.IsChildOf(head);
                if (!onHead && System.Array.IndexOf(torso, renderer.name) < 0) continue;
                var mesh = renderer.GetComponent<MeshFilter>();
                if (mesh == null || mesh.sharedMesh == null) continue;
                foreach (var vertex in mesh.sharedMesh.vertices)
                {
                    Vector3 world = renderer.transform.TransformPoint(vertex);
                    if (Mathf.Abs(world.y - mouthY) > band) continue;
                    best = side > 0f ? Mathf.Max(best, world.x) : Mathf.Min(best, world.x);
                    any = true;
                }
            }
            Assert.IsTrue(any, actor.AgentId);
            return best;
        }
        static void SavePair(string file, VelvetCharacter left, VelvetCharacter right, float height = 0.45f, float round = -0.15f)
        {
            string folder = System.Environment.GetEnvironmentVariable("APHAE_SHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            float scale = left.transform.lossyScale.y;
            Vector3 mid = (left.transform.position + right.transform.position) * 0.5f + Vector3.up * 0.58f * scale;
            Vector3 along = (right.transform.position - left.transform.position).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, along);
            var lightGo = new GameObject("whisper light");
            var key = lightGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.3f;
            key.transform.rotation = Quaternion.Euler(28f, -50f, 0f);
            var camera = new GameObject("whisper camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 1.15f * scale;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.09f, 0.07f, 0.13f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 40f;
            // The hand is on the speaker's left. That side is -side here, so Dot's wing is in the picture.
            camera.transform.position = mid - side * (1.5f * scale) + along * (round * scale) + Vector3.up * (height * scale);
            camera.transform.LookAt(mid + Vector3.up * 0.05f * scale);
            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            if (!target.IsCreated()) target.Create();
            // As in a set at night. The project keeps every look's effect switched on, and an earlier test may have left the pixelated look's palette and its own light.
            var night = PlayableSetDefinition.Load("studio").nightLook;
            var (mode, sky, equator, ground) = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = SetLookConfig.ToColor(night.ambientSky, sky);
            RenderSettings.ambientEquatorColor = SetLookConfig.ToColor(night.ambientEquator, equator);
            RenderSettings.ambientGroundColor = SetLookConfig.ToColor(night.ambientGround, ground);
            var looks = StyleStateGuard.LoadAssets();
            looks.outlineFeature.SetActive(false);
            looks.quantizeFeature.SetActive(false);
            try { RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target }); }
            finally
            {
                StyleStateGuard.Restore();
                (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (mode, sky, equator, ground);
            }
            var active = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = active;
            File.WriteAllBytes(Path.Combine(folder, file), picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            target.Release();
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(lightGo);
        }
        static float HandFaceGap(VelvetCharacter speaker, VelvetCharacter partner)
        {
            var hand = speaker.GetComponentsInChildren<Renderer>().Single(r => r.name == VelvetCharacter.RightHandPart(speaker.AgentId));
            var handMesh = hand.GetComponent<MeshFilter>().sharedMesh;
            var face = new System.Collections.Generic.List<Renderer>();
            foreach (var renderer in partner.GetComponentsInChildren<Renderer>())
                if (renderer.name == VelvetCharacter.MouthPart(partner.AgentId) || (partner.AgentId == "dave" && renderer.name == "Muzzle.001"))
                    face.Add(renderer);
            Assert.IsNotEmpty(face, partner.AgentId);
            float best = float.PositiveInfinity;
            foreach (var part in face)
            {
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                foreach (var hv in handMesh.vertices)
                {
                    Vector3 hw = hand.transform.TransformPoint(hv);
                    foreach (var fv in mesh.vertices)
                    {
                        float gap = Vector3.Distance(hw, part.transform.TransformPoint(fv));
                        if (gap < best) best = gap;
                    }
                }
            }
            return best;
        }
        static Vector3 MouthCenter(VelvetCharacter actor)
        {
            var mouth = actor.GetComponentsInChildren<Renderer>().Single(r => r.name == VelvetCharacter.MouthPart(actor.AgentId));
            return mouth.bounds.center;
        }
        [Test] public void VoicesAreShortDistinctFiniteAndFadeToSilence()
        {
            var signatures = new System.Collections.Generic.HashSet<float>();
            foreach (var id in PersonalityProfile.CastIds)
            {
                var clip = VelvetVoice.Create(id);
                try
                {
                    Assert.That(clip.length, Is.InRange(.05f,.15f));
                    Assert.AreEqual(1,clip.channels);
                    var samples=new float[clip.samples]; clip.GetData(samples,0);
                    Assert.AreEqual(0,samples[0]); Assert.AreEqual(0,samples[samples.Length-1]);
                    Assert.IsTrue(samples.All(s=> !float.IsNaN(s) && Mathf.Abs(s)<1));
                    Assert.IsTrue(signatures.Add(samples[100]));
                }
                finally { Object.DestroyImmediate(clip); }
            }
        }
    }
}
