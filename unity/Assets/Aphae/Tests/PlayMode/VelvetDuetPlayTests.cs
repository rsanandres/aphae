using System.Collections;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class VelvetDuetPlayTests : SetRoomTests
    {
        protected override string SetId => "velvet";

        [UnityTest]
        public IEnumerator ImportedBoothOpensTowardsTheCamera()
        {
            Open();
            yield return Frames(3);
            var props = Stage.transform.Find("Props").GetComponentsInChildren<Renderer>();
            Assert.Greater(props.Length, 100);
            int curtains = 0;
            foreach (var part in props)
            {
                Assert.IsNotNull(part.sharedMaterial);
                Assert.AreNotEqual("Default-Material", part.sharedMaterial.name);
                if (!part.name.StartsWith("Booth ")) continue;
                var b = part.bounds;
                Assert.GreaterOrEqual(b.min.x, 7.64f, part.name);
                Assert.LessOrEqual(b.max.x, 10.52f, part.name);
                Assert.GreaterOrEqual(b.min.z, -4.65f, part.name);
                Assert.LessOrEqual(b.max.z, -2.72f, part.name);
                Assert.LessOrEqual(b.max.y, 3.75f, part.name);
                if (part.name == "Booth stool seat")
                {
                    Assert.IsTrue(Stage.TryGetUsePose(At("confession_booth"), out var seat, out _, out _));
                    Assert.Less(Vector3.Distance(seat, new Vector3(b.center.x, b.max.y, b.center.z)), .001f);
                }
                if (!part.name.Contains("drape") && !part.name.Contains("curtain")) continue;
                curtains++;
                Assert.Greater(Mathf.Abs(b.center.x - 9.08f) - b.extents.x, 1.25f, part.name);
            }
            Assert.AreEqual(6, curtains);
        }

        [UnityTest]
        public IEnumerator EveryMoodFitsInTheBooth()
        {
            yield return EveryMoodFits("Booth", "stool seat");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator OnlyTheSpeakerIsInTheBooth([ValueSource(typeof(PersonalityProfile), nameof(PersonalityProfile.CastIds))] string id)
        {
            // ClearSpot deliberately avoids the whole narrow aisle around the booth.
            // Start one bystander in that aisle to exercise the privacy evacuation.
            yield return CloseUpShowsOnly(id, 19, 23, "Booth", PlayableSetDefinition.Load(SetId).CellToSim(5, 27));
        }

        IEnumerator Request()
        {
            yield return Frames(3);
            var ask = _root.Hud.transform.Find("DuetButton").GetComponent<Button>();
            Assert.IsTrue(ask.isActiveAndEnabled && ask.interactable);
            ask.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator DuetContactsAndAudience()
        {
            Open();
            Who("bob").Relationships.With(Who("emma").Name).Affinity = -12;
            yield return Request();
            yield return Until(() => Sim.Duet.Beat >= 8.2f, 30, "No chorus");
            foreach (string look in new[] { "Night", "Paper" })
            {
                _root.Sets.PreviewLook(look);
                yield return Frames(30);
                foreach (var (id, part) in new[] { ("emma", "Microphone stand"), ("clara", "Harmony stand") })
                {
                    var actor = (VelvetCharacter)ViewOf(id).Visual;
                    Assert.AreEqual(CharacterPose.Sing, actor.Pose);
                    var stand = Stage.GetComponentsInChildren<Renderer>().Single(r => r.name == part);
                    Assert.Less(stand.bounds.SqrDistance(actor.RightHandPoint), .01f, id);
                }
                Assert.AreEqual(VelvetReaction.Heckle, ((VelvetCharacter)ViewOf("bob").Visual).Reaction);
                var clapper = (VelvetCharacter)ViewOf("alice").Visual;
                Assert.AreEqual(VelvetReaction.Clap, clapper.Reaction);
                float min = 100, max = 0;
                for (int i = 0; i < 40; i++)
                {
                    yield return null;
                    float span = Vector3.Distance(clapper.LeftHandPoint, clapper.RightHandPoint);
                    min = Mathf.Min(span, min);
                    max = Mathf.Max(span, max);
                }
                Assert.Greater(max - min, .25f);
            }
            _root.Sets.Activate("studio");
            yield return Frames(2);
            Assert.IsFalse(_root.Hud.transform.Find("DuetButton").gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator TiredGuestDeclinesAndLeadKeepsSinging()
        {
            Open();
            Who("clara").Needs.Set(NeedType.Energy, 15);
            yield return Request();
            yield return Frames(65);
            Assert.AreEqual(VelvetReaction.Refuse, ((VelvetCharacter)ViewOf("clara").Visual).Reaction);
            Assert.AreEqual(1, Sim.Duet.Refused);
            Assert.IsTrue(At("harmony").IsAvailable);
            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("APHAE_SHOTS")))
            {
                AskForAFolder();
                yield return Look(ViewOf("clara").FocusPoint + Vector3.up * .75f, -58, 27, 9);
                yield return Shoot("declined");
            }
            yield return Until(() => Who("emma").UsingObject == At("microphone"), 15, "No solo");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator MatchedPictures()
        {
            AskForAFolder();
            Open();
            bool before = Sim.Duet == null;
            Who("bob").Relationships.With(Who("emma").Name).Affinity = -12;
            if (before)
            {
                Who("emma").Execute(Decision.GoTo(At("microphone")));
                yield return Until(() => Who("emma").UsingObject != null, 20, "No solo");
                yield return Frames(510);
            }
            else
            {
                yield return Request();
                yield return Until(() => Sim.Duet.Beat >= 8.5f, 30, "No duet");
            }
            Sim.Clock.SetSpeed(0);
            yield return Pictures(before ? "before" : "after");
        }

        IEnumerator Pictures(string prefix)
        {
            foreach (var (w, h) in new[] { (1024, 768), (1280, 720) })
            {
                View.targetTexture = null;
                _target.Release();
                _target = new RenderTexture(w, h, 24);
                View.targetTexture = _target;
                foreach (string look in new[] { "Night", "Paper" })
                {
                    _root.Sets.PreviewLook(look);
                    string name = $"{prefix}-{look}-{w}x{h}";
                    yield return Look(new Vector3(.48f, 1.2f, .1f), 0, 40, 29.2f);
                    yield return Frames(25);
                    yield return Shoot(name + "-room");
                    yield return Look(new Vector3(-5.7f, 1.8f, 1.12f), 0, 21, 11);
                    yield return Frames(8);
                    yield return Shoot(name + "-stage");
                    yield return Look(new Vector3(4.88f, 1.5f, -.76f), 0, 31, 18.5f);
                    yield return Frames(8);
                    yield return Shoot(name + "-bar");
                }
            }
        }
    }
}
