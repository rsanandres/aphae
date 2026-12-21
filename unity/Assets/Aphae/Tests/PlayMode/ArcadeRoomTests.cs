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
    [KeepsSavedSettings]
    public class ArcadeRoomTests : SetRoomTests
    {
        protected override string SetId => "arcade";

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
            for (int i = 0; i < 6; i++)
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
            CollectionAssert.AreEqual(new[] { "studio", "velvet", "arcade", "pool", "story_room", "office", "studio" }, visited);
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

        [UnityTest]
        public IEnumerator AllFivePlayTheirOwnCabinetAndLetGo()
        {
            Open();
            var sticks = Stage.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Globe")).OrderBy(r => r.bounds.center.x).ToArray();
            Assert.AreEqual(5, sticks.Length);
            var rest = sticks.Select(s => s.transform.position).ToArray();
            var players = _root.AgentViews.ToArray();
            for (int i = 0; i < players.Length; i++)
                yield return Use(players[i].Agent.Id, "cabinet_" + (i + 1));
            yield return Frames(40);
            for (int i = 0; i < players.Length; i++)
            {
                var actor = (VelvetCharacter)players[i].Visual;
                var button = sticks[i].transform.parent.GetComponentsInChildren<Renderer>().First(r => r.name.StartsWith("Button"));
                Assert.AreEqual(CharacterPose.Cabinet, actor.Pose);
                float travel = 0, press = 1;
                for (int frame = 0; frame < 30; frame++)
                {
                    yield return null;
                    travel = Mathf.Max(travel, Vector3.Distance(rest[i], sticks[i].transform.position));
                    Assert.Less(sticks[i].bounds.SqrDistance(actor.RightHandPoint), .035f, actor.AgentId + " stick");
                    press = Mathf.Min(press, button.bounds.SqrDistance(actor.LeftHandPoint));
                }
                Assert.Greater(travel, .08f);
                Assert.Less(press, .026f, actor.AgentId + " button");
                players[i].Agent.Execute(Decision.Idle);
                yield return Frames(2);
                Assert.AreEqual(rest[i], sticks[i].transform.position);
            }
        }

        [UnityTest]
        public IEnumerator TwoHandsFollowTheirPaddlesOnlyDuringTheMatch(
            [ValueSource(typeof(PersonalityProfile), nameof(PersonalityProfile.CastIds))] string id)
        {
            Open();
            string opponent = id == "emma" ? "bob" : "emma";
            var parts = Stage.GetComponentsInChildren<Renderer>();
            var puck = parts.Single(r => r.name == "Puck");
            var ice = parts.Single(r => r.name == "Ice");
            var grips = parts.Where(r => r.name.StartsWith("Grip")).OrderBy(r => r.bounds.center.x).ToArray();
            var paddles = parts.Where(r => r.name.StartsWith("Paddle")).OrderBy(r => r.bounds.center.x).ToArray();
            var centre = puck.transform.position;
            yield return Use(id, "air_hockey_left");
            yield return Frames(40);
            Assert.AreEqual(centre, puck.transform.position);
            yield return Use(opponent, "air_hockey_right");
            yield return Frames(40);
            var players = new[] { (VelvetCharacter)ViewOf(id).Visual, (VelvetCharacter)ViewOf(opponent).Visual };
            var hands = players.Select(p => p.RightHandPoint).ToArray();
            var travel = new float[2];
            float low = 0, high = 0;
            var closest = new[] { float.MaxValue, float.MaxValue };
            for (int frame = 0; frame < 110; frame++)
            {
                yield return null;
                Vector3 at = puck.transform.position - ice.bounds.center;
                low = Mathf.Min(at.x, low);
                high = Mathf.Max(at.x, high);
                Assert.Less(Mathf.Abs(at.z) + puck.bounds.extents.z, ice.bounds.extents.z);
                for (int i = 0; i < 2; i++)
                {
                    Vector3 gap = puck.bounds.center - paddles[i].bounds.center;
                    float clearance = new Vector2(gap.x, gap.z).magnitude - puck.bounds.extents.x - paddles[i].bounds.extents.x;
                    Assert.Greater(clearance, -.01f, "puck through paddle");
                    closest[i] = Mathf.Min(closest[i], clearance);
                    Vector3 hand = players[i].RightHandPoint;
                    Assert.Less(grips[i].bounds.SqrDistance(hand), .012f, players[i].AgentId);
                    travel[i] = Mathf.Max(travel[i], Vector3.Distance(hands[i], hand));
                }
            }
            Assert.Less(low, -1.3f);
            Assert.Greater(high, 1.3f);
            Assert.Less(closest.Max(), .08f, "both paddles return the puck");
            Assert.Greater(travel.Min(), .25f);
            Sim.Clock.SetSpeed(0);
            yield return Frames(2);
            Vector3 stopped = puck.transform.position;
            yield return Frames(10);
            Assert.AreEqual(stopped, puck.transform.position);
            Who(id).Execute(Decision.Idle);
            yield return Frames(2);
            Assert.AreEqual(centre, puck.transform.position);
        }

        [UnityTest]
        public IEnumerator DancersShiftWeightWithOneShoeOnTheTiles()
        {
            Open();
            foreach (string id in PersonalityProfile.CastIds)
            {
                yield return Use(id, "dance_1");
                yield return Frames(40);
                var actor = (VelvetCharacter)ViewOf(id).Visual;
                var shoes = actor.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Feet") ||
                    r.name.StartsWith("Boot") || r.name.StartsWith("Loafer")).ToArray();
                var body = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Body");
                Quaternion rest = body.rotation;
                float turn = 0, high = 0;
                for (int frame = 0; frame < 60; frame++)
                {
                    yield return null;
                    turn = Mathf.Max(turn, Quaternion.Angle(rest, body.rotation));
                    if (id == "alice" || id == "dave") continue;
                    Assert.AreEqual(2, shoes.Length);
                    Assert.AreEqual(.12f, shoes.Min(r => r.bounds.min.y), .025f, id);
                    high = Mathf.Max(high, shoes.Max(r => r.bounds.min.y));
                }
                Assert.Greater(turn, 20, id);
                if (shoes.Length > 0) Assert.Greater(high, .17f, id);
                Who(id).Execute(Decision.Idle);
                yield return Frames(2);
                Assert.AreNotEqual(CharacterPose.Dance, actor.Pose);
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EverybodyStandsOrSitsProperlyAtEveryStation()
        {
            // What somebody playing or buying a snack could stand in. Hands may reach over it.
            yield return EverybodyAtEveryStation(5 + 2 + 2 + 2 + 4, "Joystick panel", "Bumper", "Low return", "Cap",
                "Snack lower panel", "Snack side left", "Snack side right", "Snack pane");
        }

        [UnityTest]
        public IEnumerator ArcadeModelsFaceTheRoomAndLeaveBooEnoughSpace()
        {
            Open();
            yield return null;
            var props = Stage.transform.Find("Props");
            Assert.AreEqual(2, props.childCount);
            var parts = props.GetComponentsInChildren<Renderer>();
            Bounds Part(string name) => parts.Single(r => r.name == name).bounds;
            var seat = Part("Photo booth stool seat");
            Assert.IsTrue(Stage.TryGetUsePose(At("confession_booth"), out var at, out _, out _));
            Assert.AreEqual(at.x, seat.center.x, 0.001f);
            Assert.AreEqual(at.z, seat.center.z, 0.001f);
            Assert.AreEqual(at.y - 0.06f, seat.max.y, 0.001f);
            float scale = _root.Sets.ActiveDefinition.primitiveCharacterScale;
            // The widest gesture is Boo's nervous reach. The sheet extends 0.456 from the centre.
            foreach (string side in new[] { "left", "right" })
            {
                var wall = Part("Photo booth " + side + " wall");
                var curtain = Part("Photo booth curtain " + side);
                Assert.Less(curtain.max.z, wall.min.z);
                foreach (var b in new[] { wall, curtain, Part("Photo booth drape tie " + side) })
                    Assert.Greater(Mathf.Abs(b.center.x - at.x) - b.extents.x, 0.614f * scale + 0.03f);
            }
            Assert.Greater(Part("Photo booth star print").min.z - at.z, 0.456f * scale + 0.03f);
            foreach (string name in new[] { "Snack lower panel", "Snack side left", "Snack side right", "Snack pane" })
                Assert.AreEqual(1, parts.Count(r => r.name == name), name);
            var rail = Part("Snack frame left");
            for (int i = 0; i < 3; i++)
            {
                var button = Part("Snack button " + i);
                Assert.Less(button.min.z, rail.min.z - 0.01f, "button must stand proud of the frame");
                Assert.Greater(button.max.z, rail.min.z, "button must touch the frame");
            }
            var pane = parts.Single(r => r.name == "Snack pane");
            Assert.GreaterOrEqual(pane.sharedMaterial.renderQueue, (int)RenderQueue.Transparent);
            foreach (string food in new[] { "Bag 0", "Cookie 0", "Bottle 0 body" })
                Assert.Greater(Part(food).min.z, pane.bounds.max.z);
            foreach (var renderer in parts)
                Assert.IsNotNull(renderer.sharedMaterial, renderer.name);
        }

        // --- The photo booth ---

        [UnityTest, Timeout(600000)]
        public IEnumerator ThePhotoBoothCloseUpShowsTheWholeOfThemAndNobodyElse([ValueSource(typeof(PersonalityProfile), nameof(PersonalityProfile.CastIds))] string id)
        {
            yield return CloseUpShowsOnly(id, 47, 17, "Photo booth");
        }

        /// <summary>Moods move the arms, and a nervous Boo is the widest anybody gets.</summary>
        [UnityTest]
        public IEnumerator EveryMoodFitsInTheBooth()
        {
            yield return EveryMoodFits("Photo booth", "stool seat");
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

        [UnityTest]
        public IEnumerator TakeArcadeActingFrames()
        {
            AskForAFolder();
            Open();
            yield return Use("clara", "cabinet_3");
            yield return Use("alice", "air_hockey_left");
            yield return Use("dave", "air_hockey_right");
            yield return Use("emma", "dance_1");
            yield return Use("bob", "dance_4");
            yield return Frames(60);
            _root.Sets.ApplySavedView(true);
            yield return Shoot("room");
            yield return Look(ViewOf("clara").FocusPoint + Vector3.up * .4f, 60f, 24f, 6f);
            yield return Shoot("cabinet");
            yield return Look((ViewOf("alice").FocusPoint + ViewOf("dave").FocusPoint) / 2f, 0f, 35f, 12f);
            for (int i = 0; i < 3; i++)
            {
                yield return Frames(16);
                yield return Shoot("hockey-" + i);
            }
            yield return Look((ViewOf("emma").FocusPoint + ViewOf("bob").FocusPoint) / 2f, 25f, 27f, 8f);
            for (int i = 0; i < 3; i++)
            {
                yield return Frames(15);
                yield return Shoot("dance-" + i);
            }
        }

        // Use the same framing and a clear aisle to compare the props across set revisions.
        [UnityTest, Timeout(120000)]
        public IEnumerator TakeArcadePropFrames()
        {
            AskForAFolder();
            Open();
            var set = _root.Sets.ActiveDefinition;
            int column = 28;
            foreach (var agent in Sim.Agents)
            {
                agent.Position = set.CellToSim(column, 36);
                column += 5;
            }
            yield return Frames(60);
            foreach (var look in new[] { "Night", "Paper" })
            {
                _root.Sets.PreviewLook(look);
                _root.Sets.ApplySavedView(true);
                yield return Shoot("arcade-" + look);
                yield return Look(new Vector3(0, 1.2f, 3.9f), 12f, 25f, 6f);
                yield return Shoot("snacks-" + look);
                yield return Look(new Vector3(-8.25f, 1.45f, 3.6f), 0f, 25f, 7.5f);
                yield return Shoot("booth-" + look);
            }
            _root.Sets.PreviewLook("Night");
            _root.Sets.ApplySavedView(true);
            _root.CloseUp.Mode = ConfessionCamera.Always;
            Who("alice").Execute(Decision.GoTo(At("confession_booth")));
            yield return Until(() => _root.CloseUp.Active, 40f, "no close-up");
            yield return Frames(60);
            yield return Shoot("boo-Night");
            _root.Sets.PreviewLook("Paper");
            yield return Shoot("boo-Paper");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TakeArcadeFrames()
        {
            AskForAFolder();
            Open();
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
