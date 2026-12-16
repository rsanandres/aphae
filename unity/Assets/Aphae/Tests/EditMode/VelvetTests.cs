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
        VelvetCharacter Actor(string id)
        {
            var library = AssetDatabase.LoadAssetAtPath<VisualLibrary>("Assets/Settings/VisualLibrary.asset");
            var prefab = library.Find("agent/" + id);
            Assert.IsNotNull(prefab, id);
            return VelvetCharacter.Create(_root.transform, prefab, id);
        }
        [TestCase("alice", "Boo")][TestCase("bob", "Dot")][TestCase("clara", "Pip")]
        [TestCase("dave", "Mona")][TestCase("emma", "Peel")]
        public void OriginalCastHasIndependentPartsAndHeadClearance(string id, string model)
        {
            var actor = Actor(id);
            Assert.AreEqual(model, VelvetCharacter.ModelFor(id));
            Assert.IsEmpty(actor.GetComponentsInChildren<Animator>());
            var parts = actor.GetComponentsInChildren<Transform>();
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
            for (int i=0;i<17;i++) actor.Tick(1f/60,1f/60);
            Assert.Greater(Quaternion.Angle(first, arm.localRotation), 1);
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
                Assert.Greater(Quaternion.Angle(poses[i],poses[j]), 1, "indistinct mood pair");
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
