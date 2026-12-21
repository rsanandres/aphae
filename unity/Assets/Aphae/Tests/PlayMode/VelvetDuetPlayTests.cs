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

        [UnityTest]
        public IEnumerator AQueuedClickDoesNotFollowTheButtonToAnotherSimulation()
        {
            Open();
            yield return Frames(3);
            var ask = _root.Hud.transform.Find("DuetButton").GetComponent<Button>();
            Assert.IsTrue(ask.isActiveAndEnabled && ask.interactable);
            var previous = Sim;
            _root.Sets.Show(SetId, PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(SetId), 8));
            Assert.AreNotSame(previous, Sim);
            ask.onClick.Invoke();
            Assert.IsTrue(Sim.Duet.CanAsk);
            Assert.IsTrue(previous.Duet.CanAsk);
            yield return Frames(2);
            ask.onClick.Invoke();
            Assert.IsFalse(Sim.Duet.CanAsk);
        }

        [UnityTest]
        public IEnumerator ABoothCallBlocksDuetsFromTheFirstStep()
        {
            Open();
            yield return Frames(3);
            var ask = _root.Hud.transform.Find("DuetButton").GetComponent<Button>();
            Assert.IsTrue(ask.isActiveAndEnabled && ask.interactable);
            var who = Who("clara");
            who.Needs.Set(NeedType.Hunger, 90); // Open keeps everyone too hungry for producer moves.
            Assert.IsNull(Sim.Producer.BoothBlock(who));
            Assert.AreEqual(ProducerOutcome.Waiting, Sim.Producer.CallToBooth(who, BoothQuestion.Bluff).Outcome);
            Assert.IsTrue(Sim.Privacy.IsConfessing(who));
            ask.onClick.Invoke();
            Assert.IsTrue(Sim.Duet.CanAsk);
            yield return Frames(2);
            Assert.IsFalse(ask.isActiveAndEnabled);
        }

        IEnumerator Request()
        {
            yield return Frames(3);
            var ask = _root.Hud.transform.Find("DuetButton").GetComponent<Button>();
            Assert.IsTrue(ask.isActiveAndEnabled && ask.interactable);
            ask.onClick.Invoke();
        }

        IEnumerator Audience(int affinity)
        {
            Open();
            (Who("emma").Position, Who("dave").Position) = (Who("dave").Position, Who("emma").Position);
            yield return Use("clara", "microphone");
            Who("dave").Relationships.With(Who("clara").Name).Trust = 70;
            foreach (string id in new[] { "alice", "emma" })
                Who(id).Relationships.With(Who("clara").Name).Affinity = affinity;
            Sim.Duet.Request();
            yield return Until(() => Sim.Duet.Singing, 25, "No chorus");
            Assert.AreEqual("harmony", Who("dave").UsingObject?.Id);
        }

        [UnityTest]
        public IEnumerator HecklePictures()
        {
            AskForAFolder();
            yield return Audience(-12);
            yield return Until(() => Sim.Duet.Beat >= 10.6f, 20, "No heckle");
            Sim.Clock.SetSpeed(0);
            // Line up the two reacting views for the same front-on close-up.
            // Keep the actual animated pose and both simulation positions intact.
            foreach (var (id, x) in new[] { ("emma", -4.5f), ("alice", -1.9f) })
            {
                var view = ViewOf(id);
                Assert.AreEqual(VelvetReaction.Heckle, ((VelvetCharacter)view.Visual).Reaction);
                view.enabled = false;
                view.transform.SetPositionAndRotation(new Vector3(x, 0, -4.55f), Quaternion.Euler(0, 180, 0));
            }
            yield return Look(new Vector3(-3.2f, 1.23f, -4.55f), 0, 10, 6.6f);
            foreach (var (w, h) in new[] { (1024, 768), (1280, 720) })
            {
                View.targetTexture = null;
                _target.Release();
                _target = new RenderTexture(w, h, 24);
                View.targetTexture = _target;
                yield return Shoot($"heckle-{w}x{h}");
            }
        }

        [UnityTest]
        public IEnumerator AudienceFeaturesStayAttached([Values(-12, 12)] int affinity)
        {
            yield return Audience(affinity);
            yield return CheckFeatures(affinity < 0 ? VelvetReaction.Heckle : VelvetReaction.Clap);
        }

        [UnityTest]
        public IEnumerator FeaturesStayAttachedOnStageAndWhenDeclining([Values("alice", "emma")] string guest)
        {
            Open();
            var lead = guest == "alice" ? "emma" : "alice";
            (Who(guest).Position, Who("clara").Position) = (Who("clara").Position, Who(guest).Position);
            yield return Use(lead, "microphone");
            Who(guest).Needs.Set(NeedType.Energy, 15);
            Sim.Duet.Request();
            yield return Until(() => Sim.Duet.Refused == 1, 2, "No refusal");
            yield return CheckFeatures(VelvetReaction.Refuse, guest);
            Who(guest).Needs.Set(NeedType.Energy, 90);
            Who(guest).Relationships.With(Who(lead).Name).Trust = 70;
            Sim.Duet.Request();
            yield return Until(() => Sim.Duet.Singing, 25, "No duet after resting");
            Assert.AreEqual("harmony", Who(guest).UsingObject?.Id);
            yield return CheckFeatures(VelvetReaction.None);
        }

        IEnumerator CheckFeatures(VelvetReaction expected, string guest = null)
        {
            var peel = (VelvetCharacter)ViewOf("emma").Visual;
            var boo = (VelvetCharacter)ViewOf("alice").Visual;
            var banana = peel.GetComponentsInChildren<Transform>().Single(t => t.name == "Banana");
            var stem = peel.GetComponentsInChildren<Transform>().Single(t => t.name == "Tube.019");
            var sheet = boo.GetComponentsInChildren<Transform>().Single(t => t.name == "Sheet");
            var face = boo.GetComponentsInChildren<Transform>()
                .Where(t => t.name is "Eye.006" or "Eye.007" or "Mouth")
                .ToDictionary(t => t, t => sheet.InverseTransformPoint(t.position));
            Assert.AreEqual(3, face.Count);
            var start = banana.InverseTransformPoint(stem.position);
            int reacting = 0;
            float stemDrift = 0, faceDrift = 0;
            int seconds = expected == VelvetReaction.Refuse ? 7 : 16;
            for (int i = 0; i < seconds * 60; i++)
            {
                yield return null;
                if (expected == VelvetReaction.None)
                {
                    if (Sim.Duet.Singing && peel.Pose == CharacterPose.Sing && boo.Pose == CharacterPose.Sing)
                        reacting++;
                }
                else if (peel.Reaction != VelvetReaction.None || boo.Reaction != VelvetReaction.None)
                {
                    Assert.AreEqual(guest == "alice" ? VelvetReaction.None : expected, peel.Reaction);
                    Assert.AreEqual(guest == "emma" ? VelvetReaction.None : expected, boo.Reaction);
                    reacting++;
                }
                stemDrift = Mathf.Max(stemDrift, Vector3.Distance(start, banana.InverseTransformPoint(stem.position)));
                foreach (var part in face)
                    faceDrift = Mathf.Max(faceDrift, Vector3.Distance(part.Value, sheet.InverseTransformPoint(part.Key.position)));
            }
            Assert.Greater(reacting, 300);
            Assert.AreEqual(VelvetReaction.None, boo.Reaction);
            Assert.AreEqual(VelvetReaction.None, peel.Reaction);
            Debug.Log($"Velvet reaction {expected}: stem {stemDrift}, face {faceDrift}");
            Assert.Less(stemDrift, .035f);
            Assert.Less(faceDrift, .001f);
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
