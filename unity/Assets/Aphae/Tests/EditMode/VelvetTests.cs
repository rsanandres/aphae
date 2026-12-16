using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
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
            actor.SetWhispering(true);
            for (int i = 0; i < 90; i++) actor.Tick(1f / 60f, 1f / 60f);
            Assert.That(Pitch(body) - upright, Is.InRange(6f, 14f), id);
            Assert.Less(body.localPosition.z, stood - 0.08f, id);
            float reach = Vector3.Distance(actor.RightHandPoint, head.position) / Mathf.Max(0.01f, actor.transform.lossyScale.y);
            Assert.Less(reach, 0.28f, id);
            actor.SetPose(CharacterPose.Walk);
            for (int i = 0; i < 45; i++) actor.Tick(1f / 60f, 1f / 60f);
            Assert.Less(Mathf.Abs(Pitch(body) - upright), 8f, id + " leaned in while walking");
            Assert.Greater(body.localPosition.z, stood - 0.04f, id);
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
