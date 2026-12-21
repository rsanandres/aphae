using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>The Story room in the running game: where people sit and stand, a pitch and its answers, the cards on the wall, and the booth close-up.</summary>
    [KeepsSavedSettings]
    public class StoryRoomTests : SetRoomTests
    {
        protected override string SetId => "story_room";

        static readonly string[] Seats = { "table_right", "table_back", "table_left", "table_front_left", "table_front_right" };

        static CardWallView Wall => Object.FindFirstObjectByType<CardWallView>();

        // --- Bodies and furniture ---

        [UnityTest, Timeout(600000)]
        public IEnumerator EverybodyStandsAndSitsProperlyAtEveryStation()
        {
            // The coffee table, the counter and the two desks. The round table has a test of its own, because it is round.
            yield return EverybodyAtEveryStation(4, "Coffee table", "Counter", "Countertop", "Desktop");
        }

        /// <summary>All five round the table at once, and nobody in anybody else.</summary>
        [UnityTest]
        public IEnumerator FiveFitRoundTheTable()
        {
            Open();
            Bounds top = Stage.GetComponentsInChildren<Renderer>().Single(r => r.name == "Table").bounds;
            foreach (var view in _root.AgentViews.ToArray())
                foreach (string seat in Seats)
                {
                    yield return Use(view.Agent.Id, seat);
                    yield return Frames(40);
                    foreach (var filter in view.GetComponentsInChildren<MeshFilter>().Where(f => !IsReaching(f)))
                        foreach (var vertex in filter.sharedMesh.vertices)
                        {
                            Vector3 p = filter.transform.TransformPoint(vertex);
                            if (p.y > top.min.y && p.y < top.max.y && new Vector2(p.x - top.center.x, p.z - top.center.z).magnitude < top.extents.x - 0.04f)
                                Assert.Fail($"{view.Agent.Id} at {seat}: {filter.name} is in the table");
                        }
                    view.Agent.Execute(Decision.Idle);
                    yield return null;
                }
            for (int i = 0; i < 5; i++)
                yield return Use(Sim.Agents[i].Id, Seats[i]);
            yield return Frames(40);
            for (int i = 0; i < 5; i++)
                for (int j = i + 1; j < 5; j++)
                    Assert.IsFalse(BodyOf(ViewOf(Sim.Agents[i].Id)).Intersects(BodyOf(ViewOf(Sim.Agents[j].Id))), $"{Sim.Agents[i].Id} and {Sim.Agents[j].Id}");
        }

        /// <summary>The lines name a left and a right desk, jars, a big plant, a plant by the window, the windows, the film camera and a coffee machine.</summary>
        [UnityTest]
        public IEnumerator WhatTheLinesNameIsInTheRoomAndInThePicture()
        {
            Open();
            yield return Frames(3);
            _root.Sets.ApplySavedView(true);
            yield return Frames(3);
            foreach (string name in new[] { "Writer 1", "Writer 2", "Jar", "Terracotta.005", "Daylight", "Daylight.001", "Espresso", "Studio camera", "Cast lounge", "Pitch board" })
            {
                var part = Stage.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == name);
                Assert.IsNotNull(part, name + " is not in the room");
                Vector3 at = part.GetComponentInChildren<Renderer>().bounds.center;
                Vector3 seen = View.WorldToViewportPoint(at);
                Assert.IsTrue(seen.z > 0f && seen.x > 0f && seen.x < 1f && seen.y > 0f && seen.y < 1f, $"{name} is out of the picture at {seen}");
            }
        }

        // --- The round table ---

        [UnityTest]
        public IEnumerator APitchAndItsAnswersAreSeenOneBubbleAtATime()
        {
            Open();
            AgentSim pitcher = null;
            int answers = 0;
            Sim.Activities.Pitched += who => pitcher ??= who;
            Sim.Activities.PitchAnswered += (_, __, ___) => answers++;
            for (int i = 0; i < 4; i++)
                yield return Use(Sim.Agents[i].Id, Seats[i]);
            int most = 0;
            for (int i = 0; i < 40 * 60 && answers < 3; i++)
            {
                most = Mathf.Max(most, Sim.Agents.Count(a => a.UsingObject?.Type == OfficeObject.PitchTable && _root.Bubbles.FrameFor(_root.ViewOf(a)) != null));
                yield return null;
            }
            Assert.IsNotNull(pitcher);
            Assert.AreEqual(3, answers);
            Assert.AreEqual(1, most, "bubbles at once at the table");
        }

        [UnityTest]
        public IEnumerator LiveTableGesturesFollowTheSpeaker()
        {
            Open();
            AgentSim pitcher = null, respondent = null;
            Sim.Activities.Pitched += who => pitcher = who;
            Sim.Activities.PitchAnswered += (_, who, __) => respondent = who;
            yield return Use("alice", "table_right");
            yield return Use("clara", "table_back");
            yield return Until(() => pitcher != null, 10, "no pitch");
            var speaker = (VelvetCharacter)_root.ViewOf(pitcher).Visual;
            float pitchStart = speaker.RightHandPoint.y;
            yield return Frames(38);
            Assert.Greater(speaker.RightHandPoint.y - pitchStart, .42f, "the pitch opens with the right hand");
            yield return Until(() => respondent != null, 10, "no answer");
            var other = (VelvetCharacter)_root.ViewOf(respondent).Visual;
            float answerStart = other.LeftHandPoint.y;
            yield return Frames(38);
            Assert.Greater(other.LeftHandPoint.y - answerStart, .15f, "the answer lifts the opposite hand");
            Assert.AreEqual(pitchStart, speaker.RightHandPoint.y, .055f, "the pitcher has yielded");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AVisitDrivesThePicker([Values("wall_left", "wall_right")] string station)
        {
            Open();
            var view = ViewOf("alice");
            var actor = (VelvetCharacter)view.Visual;
            var wall = Wall;
            var body = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Body");
            Card placed = null;
            bool pinned = false;
            Vector3 start = default;
            Sim.Activities.CardPlaced += (who, card, pin) =>
            {
                Assert.AreSame(view.Agent, who);
                placed = card;
                pinned = pin;
                if (!pin) start = wall.SheetOf(card.Number).position;
            };

            bool sawPin = false, sawMove = false;
            for (int visit = 0; visit < 24 && !(sawPin && sawMove); visit++)
            {
                placed = null;
                Sim.Clock.SetSpeed(3);
                yield return Use("alice", station);
                for (int i = 0; i < 180 && placed == null; i++) yield return null;
                if (placed != null)
                {
                    Sim.Clock.SetSpeed(1);
                    Assert.IsTrue(actor.CarryingCard, "CardPlaced must reach the performer");
                    yield return Frames(12);
                    var parts = actor.GetComponentsInChildren<Transform>();
                    var grip = parts.Single(t => t.name == "Picker grip");
                    var pad = parts.Single(t => t.name == "Picker pad");
                    var sheet = wall.SheetOf(placed.Number);
                    var paper = sheet.GetComponent<Renderer>();
                    var end = wall.PlaceAt(placed.Place);
                    if (pinned) start = sheet.position;
                    Assert.Greater(Vector3.Distance(start, end), .18f);
                    // A conversation cannot start with someone already using the wall.
                    Assert.IsFalse(Sim.Conversations.TryStart(Who("bob"), view.Agent));
                    // The current episode is in Studio. Force its visual cue here to stress
                    // the contact solver while a real Story room stroke is underway.
                    view.Whisper(Who("bob"), 1.25f);
                    Vector3 last = sheet.position;
                    bool inFlight = false;
                    for (int frame = 0; frame < 145; frame++)
                    {
                        var tip = actor.CardPoint;
                        var contact = pad.position;
                        var hand = station == "wall_left" ? actor.LeftHandPoint : actor.RightHandPoint;
                        if (frame < 100)
                            Assert.Less(Vector3.Distance(hand, grip.position), .003f, station);
                        if (frame == 42)
                        {
                            Assert.AreEqual(8f, Mathf.DeltaAngle(0, body.localEulerAngles.x), .5f);
                            Assert.Greater(Mathf.Abs(view.transform.InverseTransformPoint(hand).x), .3f, "picker stays away from the mouth");
                        }
                        // LateUpdate places the sheet after this frame's actor update.
                        yield return null;
                        var now = sheet.position;
                        Assert.Less(Vector3.Distance(last, now), .11f, $"jump on frame {frame}");
                        if (Vector3.Distance(now, start) > .07f && Vector3.Distance(now, end) > .07f)
                        {
                            Assert.IsTrue(paper.enabled && paper.gameObject.activeInHierarchy);
                            Assert.Less(Vector3.Distance(tip, now), .005f);
                            Assert.Less(Vector3.Distance(contact, now), .05f);
                            inFlight = true;
                        }
                        last = now;
                    }
                    Assert.IsTrue(inFlight);
                    Assert.Less(Vector3.Distance(sheet.position, end), .005f);
                    Assert.IsFalse(actor.CarryingCard);
                    sawPin |= pinned;
                    sawMove |= !pinned;
                }
                view.Agent.Execute(Decision.Idle);
                yield return null;
            }
            Assert.IsTrue(sawPin && sawMove, "expected both a pin and a move");
        }

        // --- The card wall ---

        void TheWallShowsTheCards()
        {
            var cards = Sim.Activities.Cards;
            for (int number = 0; number < CardWall.Places; number++)
            {
                var card = cards.All.FirstOrDefault(c => c.Number == number);
                var sheet = Wall.SheetOf(number);
                Assert.AreEqual(card != null, sheet != null, $"card {number}");
                if (card != null)
                    Assert.Less(Vector3.Distance(Wall.PlaceAt(card.Place), sheet.position), 0.01f, $"card {number} at place {card.Place}");
            }
            Assert.AreEqual(cards.All.Count, Stage.GetComponentsInChildren<Renderer>().Count(r => r.name.StartsWith("Beat")));
            Assert.AreEqual(cards.All.Count * 2, Stage.GetComponentsInChildren<Renderer>().Count(r => r.name.StartsWith("Pencil")));
        }

        [UnityTest]
        public IEnumerator TheWallShowsTheCardsTheSimHas()
        {
            Open();
            yield return Frames(3);
            Assert.AreEqual(5, Sim.Activities.Cards.All.Count);
            TheWallShowsTheCards();
            var card = Sim.Activities.Cards.All[0];
            Assert.IsTrue(Sim.Activities.Cards.Move(card, Sim.Agents.First(a => a.Id != card.Owner).Id, new RunRandom(3)));
            yield return Frames(90);
            TheWallShowsTheCards();
            Sim.Activities.Cards.TakeDown(card);
            Sim.Activities.Cards.Pin("emma", new RunRandom(4));
            yield return Frames(90);
            TheWallShowsTheCards();
            _root.Sets.SelectLook("Paper");
            yield return Frames(3);
            TheWallShowsTheCards();
        }

        /// <summary>The same sim and the same cards in the same places after a visit to another set.</summary>
        [UnityTest]
        public IEnumerator TheWallIsTheSameAfterAVisitToAnotherSet()
        {
            Open();
            var sim = Sim;
            Sim.Activities.Cards.Move(Sim.Activities.Cards.All[0], "nobody", new RunRandom(3));
            yield return Frames(60);
            string Places() => string.Join(" ", Sim.Activities.Cards.All.Select(c => $"{c.Number}@{c.Place}"));
            string before = Places();
            _root.Sets.Activate("velvet");
            yield return Frames(30);
            Assert.IsNull(Wall);
            _root.Sets.Activate("story_room");
            yield return Frames(3);
            Assert.AreSame(sim, Sim);
            Assert.AreEqual(before, Places());
            TheWallShowsTheCards();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator StoryContactsThroughTheRelease([Values("Night", "Paper")] string look)
        {
            Open();
            _root.Sets.SelectLook(look);
            Sim.Clock.SetSpeed(0);
            yield return Frames(3);
            foreach (var view in _root.AgentViews)
            {
                view.enabled = false;
                var actor = (VelvetCharacter)view.Visual;
                var id = actor.AgentId;
                string torso = id switch { "alice" => "Sheet", "bob" => "Coat", "clara" => "Tux", "dave" => "Apron", _ => "Banana" };
                var mesh = actor.GetComponentsInChildren<MeshFilter>().Single(m => m.name == torso);
                var vertices = mesh.sharedMesh.vertices;
                float scale = view.transform.lossyScale.y;
                bool wings = id == "bob";
                var mouth = actor.GetComponentsInChildren<Renderer>().Single(r => r.name == VelvetCharacter.MouthPart(id));
                var body = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Body");
                foreach (string place in new[] { "table_right", "table_back", "wall_left", "wall_right", "writer_desk_1", "writer_desk_2", "pouf_left", "pouf_right", "confession_booth", "coffee_bar" })
                {
                    string label = $"{look} {id} {place}";
                    var station = At(place);
                    Stage.TryGetUsePose(station, out var at, out var forward, out var pose);
                    view.transform.SetPositionAndRotation(at - (pose.IsSeated() ? Vector3.up * actor.HipHeight * scale : Vector3.zero), Quaternion.LookRotation(forward));
                    actor.SetWhispering(false);
                    actor.SetMood(VelvetMood.Sad);
                    actor.SetPose(pose);
                    actor.ReadStory(station, station.Type == "desk");
                    if (place == "table_right") actor.Pitch();
                    if (place == "table_back") actor.Answer(PitchAnswer.Builds);
                    bool wall = station.Type == OfficeObject.CardWall;
                    if (wall) actor.HandleCard(place == "wall_left", Wall.PlaceAt(10), Wall.PlaceAt(1));
                    var limbs = new Transform[0];
                    for (int i = 0; i < 195; i++)
                    {
                        if (i == 151)
                        {
                            actor.ReadStory(null, false);
                            actor.SetPose(CharacterPose.Idle);
                            actor.SetWhispering(true);
                        }
                        if (wall && i == 40) actor.SetWhispering(true);
                        if (wall && i == 100) actor.SetWhispering(false);
                        actor.Tick(1f / 60, 1f / 60);
                        if (i == 0 && id != "alice")
                        {
                            limbs = actor.GetComponentsInChildren<Transform>().Where(t => wings
                                ? t.name == "ArmLeft" || t.name == "ArmRight" : t.name == "ArmLeft sleeve" || t.name == "ArmRight sleeve").ToArray();
                            Assert.AreEqual(2, limbs.Length, label);
                        }
                        foreach (var limb in limbs)
                        {
                            Assert.LessOrEqual(limb.TransformVector(wings ? Vector3.up : Vector3.forward).magnitude, 1.801f * scale, label);
                            Assert.AreEqual(scale, limb.TransformVector(Vector3.right).magnitude, .002f, label);
                            Assert.AreEqual(scale, limb.TransformVector(wings ? Vector3.forward : Vector3.up).magnitude, .002f, label);
                        }
                        if (i < 35 || i > 150 || i % 5 != 0) continue;
                        if (pose.IsSeated() || (place == "coffee_bar" && id == "alice"))
                        {
                            float bottom = float.PositiveInfinity;
                            foreach (var vertex in vertices)
                                bottom = Mathf.Min(bottom, mesh.transform.TransformPoint(vertex).y);
                            Assert.AreEqual(at.y, bottom, .016f, label + " base");
                            if (place == "coffee_bar")
                            {
                                var hem = vertices.Where(v => mesh.transform.TransformPoint(v).y < bottom + .01f);
                                Assert.Greater(hem.Max(v => at.z - mesh.transform.TransformPoint(v).z), .48f, "back edge of sheet");
                            }
                        }
                        if (wall && i <= 105)
                        {
                            var parts = actor.GetComponentsInChildren<Transform>();
                            var grip = parts.Single(t => t.name == "Picker grip");
                            var pad = parts.Single(t => t.name == "Picker pad");
                            var hand = place == "wall_left" ? actor.LeftHandPoint : actor.RightHandPoint;
                            Assert.Less(Vector3.Distance(hand, grip.position), .002f, label);
                            Assert.Greater(Vector3.Distance(hand, mouth.bounds.center) / scale, .18f, label + " grip clear of face");
                            if (i == 85)
                            {
                                var free = place == "wall_left" ? actor.RightHandPoint : actor.LeftHandPoint;
                                Assert.AreEqual(8f, Mathf.DeltaAngle(0, body.localEulerAngles.x), .5f, label);
                                Assert.Less(Vector3.Distance(free, mouth.bounds.center) / scale, id == "alice" ? .36f : .16f, label);
                            }
                            Assert.Less(Vector3.Distance(actor.CardPoint, pad.position), .05f, label);
                        }
                        if (station.Type == OfficeObject.DrinkTable)
                        {
                            var sleeve = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Latte sleeve");
                            Assert.That(Vector3.Distance(actor.RightHandPoint, sleeve.position), Is.InRange(.1f, .25f), label);
                        }
                    }
                    Assert.IsFalse(actor.GetComponentsInChildren<Renderer>().Any(r => r.name.StartsWith("Latte ") || r.name.StartsWith("Picker ")), label);
                }
            }
        }

        [UnityTest]
        public IEnumerator ThePickerCarriesTheWholeSheet()
        {
            Open();
            yield return Use("clara", "wall_right");
            yield return Frames(40);
            var actor = (VelvetCharacter)ViewOf("clara").Visual;
            var wall = Wall;
            var sheet = Sim.Activities.Cards.All.First(c => c.Owner != "clara");
            var start = wall.SheetOf(sheet.Number).position;
            Sim.Activities.Cards.Move(sheet, "clara", new RunRandom(5));
            wall.Carry(actor, sheet, false);
            var end = wall.PlaceAt(sheet.Place);
            var last = start;
            bool halfway = false;
            for (int i = 0; i < 150; i++)
            {
                // The coroutine resumes after Update and before the next LateUpdate.
                Vector3 previousTip = actor.CardPoint;
                yield return null;
                Vector3 now = wall.SheetOf(sheet.Number).position;
                Assert.Less(Vector3.Distance(last, now), .11f, $"jump on frame {i}");
                if (Vector3.Distance(now, start) > .3f && Vector3.Distance(now, end) > .3f)
                {
                    Assert.Less(Vector3.Distance(previousTip, now), .005f);
                    halfway = true;
                }
                last = now;
            }
            Assert.IsTrue(halfway);
            TheWallShowsTheCards();
        }

        // --- The booth ---

        [UnityTest, Timeout(600000)]
        public IEnumerator TheBoothCloseUpShowsTheWholeOfThemAndNobodyElse([ValueSource(typeof(PersonalityProfile), nameof(PersonalityProfile.CastIds))] string id)
        {
            yield return CloseUpShowsOnly(id, 35, 24, "Booth");
            foreach (var part in Stage.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Booth") && r.name.EndsWith("wall") || r.name == "Booth back"))
                Assert.IsFalse(part.forceRenderingOff, part.name + " is gone");
        }

        [UnityTest]
        public IEnumerator EveryMoodFitsInTheBooth()
        {
            yield return EveryMoodFits("Booth", "bench seat");
        }

        // --- Pictures and a day to look at, only when a folder is given ---

        /// <summary>One whole day as a player sees it at the first speed, with everything said at the table, and a picture every game hour.</summary>
        [UnityTest, Timeout(3600000)]
        public IEnumerator WatchADay()
        {
            AskForAFolder();
            Open(quiet: false);
            _root.CloseUp.Mode = ConfessionCamera.Never;
            _root.Sets.ApplySavedView(true);
            var log = new List<string>();
            string Clock() => $"{(int)Sim.Clock.GameMinutes / 60 % 24:00}:{(int)Sim.Clock.GameMinutes % 60:00}";
            Sim.Activities.Remarked += (who, line, _) => log.Add($"{Clock()} {CastNames.Of(who)} [{who.UsingObject?.Type ?? "up"}] {line}");
            Sim.Conversations.Started += c => log.Add($"{Clock()} (a talk starts)");
            float start = Sim.Clock.GameMinutes;
            for (int hour = 0; hour < 24; hour++)
            {
                float until = start + (hour + 1) * 60f;
                while (Sim.Clock.GameMinutes < until)
                    yield return null;
                yield return Shoot($"day-{hour:00}");
            }
            File.WriteAllLines(Path.Combine(Environment.GetEnvironmentVariable("APHAE_SHOTS"), "day.txt"), log);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TakeStoryRoomFrames()
        {
            AskForAFolder();
            Open();
            _root.CloseUp.Mode = ConfessionCamera.Never;

            void Clear()
            {
                int i = 0;
                foreach (var agent in Sim.Agents)
                {
                    agent.Execute(Decision.Idle);
                    agent.Position = PlayableSetDefinition.Load("story_room").CellToSim(new[] { 44, 38, 32, 44, 38 }[i], new[] { 19, 19, 19, 25, 25 }[i++]);
                    _root.Bubbles.Hide(_root.ViewOf(agent));
                    _root.ViewOf(agent).Snap();
                }
            }
            Vector3 Between(params string[] ids) => ids.Select(id => ViewOf(id).FocusPoint).Aggregate((a, b) => a + b) / ids.Length;

            // All five, each at something.
            yield return Use("alice", "wall_left");
            yield return Use("bob", "couch_left");
            yield return Use("clara", "table_right");
            yield return Use("dave", "writer_desk_1");
            yield return Use("emma", "coffee_bar");
            yield return Frames(40);
            _root.Sets.ApplySavedView(true);
            yield return Shoot("whole-set");
            yield return Look(ViewOf("alice").FocusPoint, 0f, 20f, 9f);
            yield return Shoot("wall-boo");
            yield return Look(ViewOf("dave").FocusPoint, 25f, 25f, 8f);
            yield return Shoot("desk-left-mona");
            yield return Look(ViewOf("emma").FocusPoint, -30f, 25f, 8f);
            yield return Shoot("counter-peel");

            // A pitch with everybody seated, and the first answers.
            Clear();
            AgentSim pitcher = null, from = null;
            Sim.Activities.Pitched += who => pitcher = who;
            Sim.Activities.PitchAnswered += (_, who, __) => from = who;
            for (int i = 0; i < 5; i++)
            {
                Sim.Agents[i].Position = At(Seats[i]).UsePoint;
                Sim.Agents[i].Execute(Decision.GoTo(At(Seats[i])));
            }
            yield return Until(() => Sim.Agents.All(a => a.UsingObject != null), 20f, "not all seated");
            yield return Frames(20);
            yield return Look(Between("alice", "bob", "clara", "dave", "emma"), 0f, 38f, 13f);
            yield return Until(() => pitcher != null, 30f, "no pitch");
            yield return Frames(40);
            yield return Shoot("pitch");
            _root.Sets.ApplySavedView(true);
            yield return Shoot("pitch-whole-set");
            yield return Look(Between("alice", "bob", "clara", "dave", "emma"), 0f, 38f, 13f);
            for (int i = 0; i < 4; i++)
            {
                from = null;
                yield return Until(() => from != null, 10f, "no answer");
                yield return Frames(40);
                yield return Shoot("pitch-answer-" + i);
            }
            yield return Look(Between("alice", "bob", "clara", "dave", "emma"), 55f, 20f, 12f);
            yield return Shoot("table-from-the-right");
            yield return Look(Between("alice", "bob", "clara", "dave", "emma"), -55f, 20f, 12f);
            yield return Shoot("table-from-the-left");

            // A rival turns one down.
            Clear();
            AgentSim boo = Who("alice"), mona = Who("dave");
            boo.Relationships.With(mona.Name).Affinity = mona.Relationships.With(boo.Name).Affinity = -60f;
            PitchAnswer? how = null;
            Sim.Activities.PitchAnswered += (_, __, answer) => how = answer;
            for (int tries = 0; tries < 10 && how != PitchAnswer.ShootsDown; tries++)
            {
                Sim.Clock.SetSpeed(1);
                yield return Use("alice", "table_front_left");
                yield return Use("dave", "table_front_right");
                yield return Frames(30);
                yield return Look(Between("alice", "dave"), 0f, 30f, 10f);
                how = null;
                for (int i = 0; i < 25 * 60 && how == null; i++)
                    yield return null;
                if (how == PitchAnswer.ShootsDown)
                    break;
                Clear();
                Sim.Clock.SetSpeed(3);
                yield return Frames(60 * 180);
            }
            Sim.Clock.SetSpeed(1);
            yield return Frames(40);
            yield return Shoot("shot-down");

            Clear();
            yield return Use("alice", "writer_desk_1");
            yield return Use("clara", "writer_desk_2");
            yield return Frames(40);
            yield return Look(Between("alice", "clara"), 0f, 30f, 10f);
            yield return Shoot("desks-boo-pip");
            yield return Look(Between("alice", "clara"), 60f, 20f, 9f);
            yield return Shoot("desks-side");
            Clear();
            yield return Use("emma", "writer_desk_1");
            yield return Use("bob", "writer_desk_2");
            yield return Frames(40);
            yield return Look(Between("emma", "bob"), 0f, 30f, 10f);
            yield return Shoot("desks-peel-dot");

            Clear();
            yield return Use("clara", "wall_left");
            yield return Use("dave", "wall_right");
            for (int i = 0; i < 3; i++)
            {
                yield return Frames(i == 0 ? 60 : 60 * 4);
                yield return Look(Between("clara", "dave"), 0f, 48f, 9f);
                yield return Shoot("wall-" + i);
            }

            Clear();
            yield return Use("alice", "coffee_bar");
            yield return Frames(40);
            yield return Look(ViewOf("alice").FocusPoint, 0f, 30f, 8f);
            yield return Shoot("counter-boo");
            yield return Look(ViewOf("alice").FocusPoint, 70f, 20f, 7f);
            yield return Shoot("counter-boo-side");

            Clear();
            yield return Use("alice", "couch_left");
            yield return Use("emma", "couch_center");
            yield return Use("clara", "couch_right");
            yield return Use("bob", "pouf_left");
            yield return Use("dave", "pouf_right");
            yield return Frames(40);
            yield return Look(Between("emma"), 0f, 35f, 11f);
            yield return Shoot("couch-and-poufs");
            yield return Look(Between("emma"), 50f, 20f, 10f);
            yield return Shoot("couch-side");
            Clear();
            yield return Use("alice", "pouf_left");
            yield return Use("emma", "pouf_right");
            yield return Frames(40);
            yield return Look(Between("alice", "emma"), 0f, 30f, 10f);
            yield return Shoot("poufs-boo-peel");

            Clear();
            _root.CloseUp.Mode = ConfessionCamera.Always;
            boo.Execute(Decision.GoTo(At("confession_booth")));
            yield return Until(() => _root.CloseUp.Active, 40f, "no close-up");
            yield return Frames(90);
            yield return Shoot("booth-boo");
            _root.CloseUp.Mode = ConfessionCamera.Never;
            yield return Until(() => !_root.CloseUp.Active, 60f, "still in the close-up");
            boo.Execute(Decision.GoTo(At("confession_booth")));
            yield return Until(() => boo.UsingObject != null, 40f, "never in the booth");
            yield return Frames(20);
            yield return Look(ViewOf("alice").FocusPoint, 0f, 25f, 10f);
            yield return Shoot("booth-outside");
            yield return Look(ViewOf("alice").FocusPoint, 50f, 25f, 9f);
            yield return Shoot("booth-outside-right");
            yield return Look(ViewOf("alice").FocusPoint, -50f, 25f, 9f);
            yield return Shoot("booth-outside-left");

            _root.Sets.SelectLook("Paper");
            _root.Sets.ApplySavedView(true);
            yield return Frames(5);
            yield return Shoot("room-paper");
        }
    }
}
