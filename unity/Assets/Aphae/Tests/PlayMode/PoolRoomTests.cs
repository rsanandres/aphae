using System;
using System.Collections;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    /// <summary>The Pool in the running game: the way into the water and out, where people stand, sit and float, the cabin close-up, and what a splash looks like.</summary>
    [KeepsSavedSettings]
    public class PoolRoomTests : SetRoomTests
    {
        protected override string SetId => "pool";

        const float WaterLevel = 1.1f;

        static Bounds Group(string name)
        {
            var parts = Stage.GetComponentsInChildren<Transform>().First(t => t.name == name).GetComponentsInChildren<Renderer>();
            var bounds = parts[0].bounds;
            foreach (var part in parts)
                bounds.Encapsulate(part.bounds);
            return bounds;
        }

        // --- Bodies and furniture ---

        static IEnumerator CheckRelease(VelvetCharacter actor)
        {
            if (actor.AgentId == "alice") { yield return Frames(35); yield break; } // detached hands
            bool wings = actor.AgentId == "bob";
            var limbs = actor.GetComponentsInChildren<Transform>()
                .Where(t => wings ? t.name == "ArmLeft" || t.name == "ArmRight" : t.name.EndsWith(" sleeve"))
                .ToArray();
            Assert.AreEqual(2, limbs.Length, actor.AgentId);
            float scale = actor.transform.lossyScale.x;
            for (int i = 0; i < 35; i++)
            {
                yield return null;
                foreach (var limb in limbs)
                {
                    string frame = $"{actor.AgentId} {limb.name} on exit frame {i}";
                    // The sleeve's long axis is Z. Dot extends the wing along Y.
                    Assert.AreEqual(scale, limb.TransformVector(Vector3.right).magnitude, .002f, frame);
                    Assert.AreEqual(scale, limb.TransformVector(wings ? Vector3.forward : Vector3.up).magnitude, .002f, frame);
                }
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator BothHandsShieldTheTurningFace([Values("ring_front", "ring_back")] string station)
        {
            Open();
            Stage.TryGetUsePose(At(station == "ring_front" ? "ring_back" : "ring_front"), out var other, out _, out _);
            foreach (string id in new[] { "clara", "emma" })
            {
                yield return Use(id, station);
                yield return Frames(50);
                var actor = (VelvetCharacter)ViewOf(id).Visual;
                var parts = actor.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
                float scale = actor.transform.lossyScale.y;
                foreach (bool funny in new[] { true, false })
                {
                    actor.Splash(other, false, funny);
                    for (int frame = 1; frame <= 60; frame++)
                    {
                        yield return null;
                        if (frame < 17 || frame > 30) continue;
                        void CheckHand(string arm, string eye, Vector3 hand)
                        {
                            var centre = parts[eye].GetComponent<Renderer>().bounds.center;
                            string label = $"{id} {station} {arm} funny={funny} frame {frame}";
                            Assert.Less(Vector3.Distance(hand, centre), .25f * scale, label + " missed eye");
                            Assert.Less(parts[arm].localScale.x, 2.35f, label + " stretched");
                        }
                        CheckHand("ArmLeft", id == "clara" ? "Eye" : "Eye.004", actor.LeftHandPoint);
                        CheckHand("ArmRight", id == "clara" ? "Eye.001" : "Eye.005", actor.RightHandPoint);
                    }
                }
                Who(id).Execute(Decision.Idle);
                yield return Until(() => !Who(id).OffTheFloor, 15, "swim exit");
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EverybodyStandsSitsOrFloatsProperlyAtEveryStation()
        {
            // The bar, and the top of the little table.
            yield return EverybodyAtEveryStation(2, "Cabinet", "Table");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator CastContactsAndSplashRecovery()
        {
            Open();
            bool pictures = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APHAE_SHOTS"));
            if (pictures) AskForAFolder();
            foreach (string id in PersonalityProfile.CastIds)
            {
                var agent = Who(id);
                var view = ViewOf(id);
                var actor = (VelvetCharacter)view.Visual;
                Transform body = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Body");
                yield return Use(id, "lounger_left");
                yield return Frames(60);
                Assert.Less(body.up.y, .55f, id + " still upright");
                var meshes = actor.GetComponentsInChildren<MeshFilter>().Where(m => !IsReaching(m)).ToArray();
                var points = meshes.SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v))).ToArray();
                Assert.Greater(points.Min(p => p.y), .84f, id + " through the cushion");
                float pillow = points.Where(p => p.z > -.87f && p.z < -.16f).Min(p => p.y);
                Assert.That(pillow, Is.InRange(1.14f, 1.34f), id + " on pillow");
                agent.Execute(Decision.Idle);
                yield return CheckRelease(actor);
                Assert.Greater(body.up.y, .9f, id + " still reclining");
                yield return Use(id, "edge_front");
                yield return Frames(45);
                var shoes = meshes.Where(m => m.name.StartsWith("Boot") || m.name.StartsWith("Loafer") || m.name.StartsWith("Feet")).ToArray();
                int expectedShoes = id == "clara" || id == "bob" || id == "emma" ? 2 : 0;
                Assert.AreEqual(expectedShoes, shoes.Length, id + " shoes at the edge");
                float water = Group("Water").max.y;
                foreach (var shoe in shoes)
                {
                    float low = float.MaxValue;
                    for (int i = 0; i < 90; i++)
                    {
                        low = Mathf.Min(low, shoe.GetComponent<Renderer>().bounds.min.y);
                        yield return null;
                    }
                    Assert.Less(low, water + .025f, id + " toes never touch the water");
                }
                agent.Execute(Decision.Idle);
                yield return CheckRelease(actor);
                yield return Until(() => !agent.OffTheFloor, 10, "still sitting at edge");
                if (!At("ring_back").Suits(agent)) continue;

                yield return Use(id, "ring_back");
                yield return Frames(60);
                var station = view.transform.position;
                foreach (var hand in new[] { actor.LeftHandPoint, actor.RightHandPoint })
                {
                    float radius = Vector3.ProjectOnPlane(hand - station, Vector3.up).magnitude;
                    Assert.That(radius, Is.InRange(.72f, 1.26f), id + " hand over ring");
                    Assert.That(hand.y, Is.InRange(1.28f, 1.56f), id + " hand on ring");
                }
                Stage.TryGetUsePose(At("ring_front"), out Vector3 other, out _, out _);
                yield return Look(new Vector3(-6.55f, 1.48f, .08f), -15, 29, 6);
                actor.Splash(other, true, false);
                yield return Frames(17);
                Assert.Greater(Mathf.Max(actor.LeftHandPoint.y, actor.RightHandPoint.y), 1.78f, id + " throw");
                if (pictures) yield return Shoot(id + "-throw");
                yield return Frames(60);
                actor.Splash(other, false, true);
                yield return Frames(23);
                Assert.Greater(Mathf.Min(actor.LeftHandPoint.y, actor.RightHandPoint.y), 1.65f, id + " shields eyes");
                if (pictures) yield return Shoot(id + "-shield");
                yield return Frames(60);
                Assert.Less(Mathf.Max(actor.LeftHandPoint.y, actor.RightHandPoint.y), 1.6f, id + " recovered");
                agent.Execute(Decision.Idle);
                yield return Until(() => !agent.OffTheFloor, 15, "still swimming");
            }
        }

        /// <summary>All the way in and out for everybody who swims: never through the side of the pool, and never with the head under the water.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator IntoTheWaterAndOutAgainWithTheHeadUp([Values("ring_back", "ring_front")] string ring)
        {
            Open();
            Bounds tub = Group("Plunge pool");
            float surface = Group("Water").max.y;
            foreach (string id in new[] { "alice", "bob", "clara", "emma" })
            {
                var view = ViewOf(id);
                var mouth = view.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == VelvetCharacter.MouthPart(id));
                bool over = false;
                void Look()
                {
                    Bounds body = BodyOf(view);
                    if (Who(id).InTheWater)
                        Assert.Greater(mouth.bounds.center.y, surface, id + " face below the surface");
                    if (Who(id).OffTheFloor)
                        Assert.Greater(body.max.y, WaterLevel + 0.35f, $"{id} under the water at {view.transform.position}");
                    // Over the near side, where the ladder is, the feet are on top of it.
                    if (Who(id).State == AgentState.Walking && Mathf.Abs(view.transform.position.z - (tub.min.z + 0.2f)) < 0.1f && view.transform.position.x < tub.max.x)
                    {
                        over = true;
                        Assert.Greater(view.transform.position.y, 0.75f, $"{id} walks through the side");
                    }
                }
                Who(id).Position = At(ring).UsePoint;
                view.Snap();
                Who(id).Execute(Decision.GoTo(At(ring)));
                yield return Until(() => { Look(); return Who(id).UsingObject != null; }, 20f, $"{id} never got in");
                yield return Frames(60);
                Assert.IsTrue(over, "the ladder is in the way");
                Look();
                Who(id).Execute(Decision.Idle);
                yield return Until(() => { Look(); return !Who(id).OffTheFloor; }, 20f, $"{id} never got out");
                yield return Frames(30);
                Assert.Less(view.transform.position.y, 0.05f, id + " is back on the deck");
            }
        }

        [UnityTest]
        public IEnumerator TwoInTheRingsAreInTheMiddleOfThemAndApart()
        {
            Open();
            yield return Use("alice", "ring_back");
            yield return Use("emma", "ring_front");
            yield return Frames(60);
            Assert.IsFalse(BodyOf(ViewOf("alice")).Intersects(BodyOf(ViewOf("emma"))));
            foreach (var (id, colour) in new[] { ("alice", "back"), ("emma", "front") })
            {
                var floats = Stage.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Float")).ToArray();
                var near = floats.Where(r => Vector3.Distance(r.bounds.center, ViewOf(id).transform.position + Vector3.up) < 2f).ToArray();
                Assert.Greater(near.Length, 10, colour);
                Bounds tube = near[0].bounds;
                foreach (var part in near)
                    tube.Encapsulate(part.bounds);
                Vector3 off = tube.center - ViewOf(id).transform.position;
                off.y = 0f;
                Assert.Less(off.magnitude, 0.3f, $"{id} is beside the {colour} ring, not in it");
            }
        }

        /// <summary>Mona says the left lounger gets more shade, so it has to.</summary>
        [UnityTest]
        public IEnumerator TheLeftLoungerIsOnTheLeftAndHasMoreShade()
        {
            Open();
            yield return Frames(3);
            Assert.IsTrue(Stage.TryGetUsePose(At("lounger_left"), out Vector3 left, out _, out _));
            Assert.IsTrue(Stage.TryGetUsePose(At("lounger_right"), out Vector3 right, out _, out _));
            Assert.Less(View.WorldToScreenPoint(left).x, View.WorldToScreenPoint(right).x);
            Bounds shade = Group("Parasol");
            float Under(Bounds bed) =>
                Mathf.Max(0f, Mathf.Min(shade.max.x, bed.max.x) - Mathf.Max(shade.min.x, bed.min.x)) *
                Mathf.Max(0f, Mathf.Min(shade.max.z, bed.max.z) - Mathf.Max(shade.min.z, bed.min.z));
            Bounds one = Group("Daybed"), other = Group("Daybed.001");
            Assert.Less(one.center.x, other.center.x);
            Assert.Greater(Under(one), Under(other) + 0.5f);
        }

        [UnityTest]
        public IEnumerator ThePoleIsOffEveryWalkableCellAndSavedRoutesStillFit()
        {
            Open();
            yield return Frames(3);
            var set = _root.Sets.ActiveDefinition;
            var pole = Group("Pole.003");
            var at = set.WorldXZToSim(-pole.center.x, pole.center.z);
            Assert.IsFalse(Sim.Nav.IsWalkable(at));
            Assert.IsTrue(Sim.Nav.IsFree(new Vector2Int(25, 12)), "the pool edge is a walkway");
            // The previous pole blocker was wholly inside the left lounger.
            // No new wall or hole anywhere, including the approach to the ladder.
            var old = PlayableSetDefinition.Load(SetId);
            old.blockedRects = old.blockedRects.Concat(new[] {
                new SetBlockedRect { minCol = 16, maxCol = 17, minRow = 17, maxRow = 18 }
            }).ToArray();
            CollectionAssert.AreEqual(PlayableSetBuilder.CreateOffice(old).StaticBlockedCells, Sim.Office.StaticBlockedCells);
            for (int col = 0; col < set.grid.columns; col++)
                for (int row = 0; row < set.grid.rows; row++)
                {
                    if (!Sim.Nav.IsFree(new Vector2Int(col, row)))
                        continue;
                    var floor = Stage.ToWorld(set.CellToSim(col, row), 0f);
                    var offset = floor - pole.center;
                    offset.y = 0f;
                    Assert.Greater(offset.magnitude, 0.7f + pole.extents.x, $"pole at {col}, {row}");
                }
        }

        [UnityTest]
        public IEnumerator TheParasolLeavesFacesAndNamesInView([Values(1024, 1280)] int width)
        {
            Open();
            View.targetTexture = null;
            _target.Release();
            int height = width == 1024 ? 768 : 720;
            _target = new RenderTexture(width, height, 24);
            View.targetTexture = _target;
            var canvas = _root.Hud.Canvas;
            canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
            canvas.scaleFactor = Mathf.Sqrt(width * height / (Hud.ReferenceWidth * Hud.ReferenceHeight));
            yield return Frames(12);
            var parasol = Stage.GetComponentsInChildren<Transform>().Single(t => t.name == "Parasol");
            var parts = parasol.GetComponentsInChildren<Renderer>();
            var shade = Group("Parasol");
            bool Cut() => parts.All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly);
            void Check()
            {
                if (Cut())
                    return;
                foreach (var view in _root.AgentViews)
                {
                    var label = _root.Labels.transform.Find("Label " + view.Agent.Name).GetComponent<TMPro.TMP_Text>();
                    var box = label.textBounds;
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(View, label.transform.TransformPoint(box.min));
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(View, label.transform.TransformPoint(box.max));
                    Assert.Greater(high.x, low.x, "empty name");
                    // Project the full label, including its corners, and the face.
                    foreach (var point in new[] { low, high, new Vector2(low.x, high.y), new Vector2(high.x, low.y),
                        (low + high) / 2f, (Vector2)View.WorldToScreenPoint(view.Visual.BubbleAnchor.position - Vector3.up * 0.5f) })
                        Assert.IsFalse(shade.IntersectRay(View.ScreenPointToRay(point)), view.Agent.Id);
                }
            }
            Assert.IsFalse(Cut(), "the parasol should be visible on arrival");
            Check();
            var boo = Who("alice");
            boo.Execute(Decision.GoTo(At("ring_front")));
            bool cut = false;
            for (int i = 0; i < 1200 && !boo.OffTheFloor; i++)
            {
                yield return null;
                cut |= Cut();
                Check();
            }
            Assert.IsTrue(boo.OffTheFloor, "Boo did not reach the ladder");
            Assert.IsTrue(cut, "the parasol never gave way on the walk");
            yield return Until(() => boo.UsingObject != null && !Cut(), 20f, "shade did not return after the walk");
            Check();
        }

        // --- A splash ---

        [UnityTest]
        public IEnumerator ASplashIsSeenAndBothSaySomething()
        {
            Open();
            bool splashed = false;
            AgentSim from = null, to = null;
            Sim.Activities.Splashed += (a, b, _) => { splashed = true; from = a; to = b; };
            for (int tries = 0; tries < 12 && !splashed; tries++)
            {
                yield return Use("alice", "ring_back");
                yield return Use("clara", "ring_front");
                for (int i = 0; i < 15 * 60 && !splashed; i++)
                    yield return null;
            }
            Assert.IsTrue(splashed);
            yield return Frames(3);
            var burst = _root.GetComponentsInChildren<ParticleSystem>().Single(p => p.name == "Burst");
            Assert.Greater(burst.particleCount, 10, "drops");
            Assert.IsNotNull(_root.Bubbles.FrameFor(_root.ViewOf(from)));
            yield return Frames(90);
            Assert.IsNotNull(_root.Bubbles.FrameFor(_root.ViewOf(to)));
        }

        [UnityTest]
        public IEnumerator ImportedPropsFitTheSet([Values("Night", "Paper")] string look)
        {
            Open();
            _root.Sets.SelectLook(look);
            yield return Frames(6);
            var bench = Group("Cabin bench seat");
            var back = Group("Cabin back");
            var bar = Group("Cabinet");
            Assert.AreEqual(.76f, bench.max.y, .005f);
            Assert.Greater(back.min.z - bench.center.z, .456f * 1.45f + .03f);
            foreach (string side in new[] { "left", "right" })
            {
                var wall = Group($"Cabin {side} wall");
                var fabric = Group($"Cabin curtain {side} fabric");
                Assert.GreaterOrEqual(wall.max.z, back.min.z);
                Assert.LessOrEqual(fabric.min.z, wall.min.z);
                Assert.GreaterOrEqual(fabric.max.z + .01f, wall.min.z);
                foreach (var part in new[] { wall, fabric, Group($"Cabin curtain {side} tie") })
                    Assert.Greater(Mathf.Abs(part.center.x - bench.center.x) - part.extents.x, .614f * 1.45f + .03f);
            }
            var tall = Group("Lagoon fizz");
            var shortOne = Group("Blood orange");
            Assert.Greater(tall.size.y, shortOne.size.y + .2f);
            Assert.IsFalse(tall.Intersects(shortOne));
            foreach (var bottle in new[] { tall, shortOne })
            {
                Assert.AreEqual(bar.max.y, bottle.min.y, .005f);
                Assert.Greater(bottle.min.x, bar.min.x);
                Assert.Less(bottle.max.x, Group("Tube.047").min.x);
                Assert.Greater(bottle.min.z, bar.min.z);
                Assert.Less(bottle.max.z, bar.max.z);
            }
        }

        /// <summary>Somebody left in a ring when another set comes on is still in it on the way back.</summary>
        [UnityTest]
        public IEnumerator ASwimmerIsStillInTheWaterAfterAVisitToAnotherSet()
        {
            Open();
            var sim = Sim;
            yield return Use("clara", "ring_back");
            _root.Sets.Activate("velvet");
            yield return Frames(30);
            _root.Sets.Activate("pool");
            yield return Frames(30);
            Assert.AreSame(sim, Sim);
            Assert.AreSame(At("ring_back"), Who("clara").UsingObject);
            Assert.Greater(BodyOf(ViewOf("clara")).max.y, WaterLevel + 0.5f);
        }

        // --- The cabin ---

        [UnityTest, Timeout(600000)]
        public IEnumerator TheCabinCloseUpShowsTheWholeOfThemAndNobodyElse([ValueSource(typeof(PersonalityProfile), nameof(PersonalityProfile.CastIds))] string id)
        {
            yield return CloseUpShowsOnly(id, 14, 14, "Cabin");
            // A wall that is not drawn leaves a gap with the night behind it.
            foreach (var part in Stage.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Cabin") && r.name.EndsWith("wall") || r.name == "Cabin back"))
                Assert.IsFalse(part.forceRenderingOff, part.name + " is gone");
        }

        [UnityTest]
        public IEnumerator EveryMoodFitsInTheCabin()
        {
            yield return EveryMoodFits("Cabin", "bench seat");
        }

        // --- Pictures to look at, only when a folder is given ---

        [UnityTest, Timeout(600000)]
        public IEnumerator PoolShieldFrames()
        {
            AskForAFolder();
            Open();
            _root.CloseUp.Mode = ConfessionCamera.Never;
            foreach (string station in new[] { "ring_front", "ring_back" })
            foreach (string id in new[] { "clara", "emma" })
            {
                yield return Use(id, station);
                yield return Frames(50);
                Stage.TryGetUsePose(At(station == "ring_front" ? "ring_back" : "ring_front"), out var other, out _, out _);
                var view = ViewOf(id);
                var actor = (VelvetCharacter)view.Visual;
                yield return Look(view.transform.position + Vector3.up * .65f, station == "ring_front" ? 26 : -19, 25, 6);
                actor.Splash(other, false, true);
                foreach (int frame in new[] { 9, 18, 27, 36, 45, 54 })
                {
                    yield return Frames(6);
                    yield return Shoot($"{station}-{id}-{frame}");
                }
                view.Agent.Execute(Decision.Idle);
                yield return Until(() => !view.Agent.OffTheFloor, 15, "swim exit");
            }
        }

        // Fixed world framing so the same cameras can be run against the old poses.
        [UnityTest, Timeout(900000)]
        public IEnumerator PoolActionFrames()
        {
            AskForAFolder();
            Open();
            _root.CloseUp.Mode = ConfessionCamera.Never;
            void ResetCast()
            {
                int i = 0;
                foreach (var actor in Sim.Agents)
                {
                    actor.Execute(Decision.Idle);
                    actor.Position = _root.Sets.ActiveDefinition.CellToSim(32 + 5 * i++, 8);
                    _root.Bubbles.Hide(_root.ViewOf(actor));
                    _root.ViewOf(actor).Snap();
                }
            }
            foreach (string id in PersonalityProfile.CastIds)
            {
                ResetCast();
                yield return Use(id, "lounger_left");
                yield return Frames(60);
                yield return Look(new Vector3(4.25f, 1.42f, -1.28f), 38, 38, 6);
                yield return Shoot(id + "-rest");
                yield return Look(new Vector3(4.25f, 1.42f, -1.28f), 75, 15, 6);
                yield return Shoot(id + "-side");
                ResetCast();
                yield return Use(id, "edge_front");
                yield return Frames(60);
                yield return Look(new Vector3(.84f, 1.4f, -.7f), 45, 24, 6);
                yield return Shoot(id + "-edge");
                if (!At("ring_back").Suits(Who(id)))
                    continue;
                ResetCast();
                var actor = Who(id);
                actor.Position = At("ring_back").UsePoint;
                ViewOf(id).Snap();
                actor.Execute(Decision.GoTo(At("ring_back")));
                yield return Until(() => actor.Height > .35f, 10, "ladder");
                yield return Look(new Vector3(-4.12f, 1.26f, -4), -35, 18, 6);
                yield return Shoot(id + "-ladder");
                yield return Until(() => actor.InTheWater && actor.Height < .08f, 10, "swimming");
                yield return Frames(12);
                yield return Look(new Vector3(-4.7f, 1.16f, -2), -145, 25, 6);
                yield return Shoot(id + "-swim");
                yield return Until(() => actor.UsingObject != null, 10, "ring");
                yield return Frames(60);
                yield return Look(new Vector3(-6.55f, 1.48f, .08f), -15, 29, 6);
                yield return Shoot(id + "-float");
            }
            bool hit = false;
            Sim.Activities.Splashed += (_, __, ___) => hit = true;
            for (int attempt = 0; attempt < 12 && !hit; ++attempt)
            {
                ResetCast();
                yield return Use("bob", "ring_back");
                yield return Use("clara", "ring_front");
                yield return Look(new Vector3(-4.45f, 1.48f, -.82f), -22, 23, 9);
                for (int i = 0; i < 900 && !hit; i++)
                    yield return null;
            }
            Assert.IsTrue(hit);
            yield return Frames(9);
            yield return Shoot("throw");
            yield return Frames(14);
            yield return Shoot("flinch");
            ResetCast();
            foreach (string look in new[] { "Night", "Paper" })
            {
                _root.Sets.SelectLook(look);
                yield return Frames(6);
                yield return Look(new Vector3(8.25f, 1.4f, 3.62f), 23, 21, 7);
                yield return Shoot(look + "-cabin");
                yield return Look(new Vector3(4.4f, 1.2f, 3.38f), 6, 18, 6);
                yield return Shoot(look + "-bar");
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TakePoolFrames()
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
                    agent.Position = PlayableSetDefinition.Load("pool").CellToSim(new[] { 22, 16, 10, 7, 1 }[i], new[] { 11, 10, 11, 16, 16 }[i++]);
                    _root.Bubbles.Hide(_root.ViewOf(agent));
                    _root.ViewOf(agent).Snap();
                }
            }

            // All five, each at something.
            yield return Use("alice", "ring_back");
            yield return Use("clara", "ring_front");
            yield return Use("dave", "lounger_left");
            yield return Use("bob", "table_side");
            yield return Use("emma", "edge_front");
            yield return Frames(60);
            _root.Sets.ApplySavedView(true);
            yield return Shoot("whole-set");
            yield return Look((ViewOf("alice").FocusPoint + ViewOf("clara").FocusPoint) / 2f, 0f, 35f, 13f);
            yield return Shoot("rings");
            yield return Look(ViewOf("alice").FocusPoint, 25f, 20f, 7f);
            yield return Shoot("ring-back-boo");
            yield return Look(ViewOf("clara").FocusPoint, -25f, 20f, 7f);
            yield return Shoot("ring-front-pip");

            bool splashed = false;
            Sim.Activities.Splashed += (_, __, ___) => splashed = true;
            for (int tries = 0; tries < 12 && !splashed; tries++)
            {
                Clear();
                yield return Use("emma", "ring_back");
                yield return Use("clara", "ring_front");
                yield return Look((ViewOf("emma").FocusPoint + ViewOf("clara").FocusPoint) / 2f, 0f, 30f, 12f);
                for (int i = 0; i < 15 * 60 && !splashed; i++)
                    yield return null;
            }
            yield return Frames(6);
            yield return Shoot("splash-1");
            yield return Frames(80);
            yield return Shoot("splash-2");

            // On the ladder, one step after the other.
            Clear();
            Who("alice").Position = At("ring_front").UsePoint;
            Who("alice").Execute(Decision.GoTo(At("ring_front")));
            for (int i = 0; i < 5; i++)
            {
                yield return Until(() => Who("alice").Height > 0.6f || i > 0, 15f, "never on the ladder");
                yield return Look(ViewOf("alice").FocusPoint, 20f, 25f, 8f);
                yield return Shoot("ladder-" + i);
                yield return Frames(18);
            }

            Clear();
            yield return Use("dave", "lounger_left");
            yield return Use("bob", "lounger_right");
            yield return Frames(60);
            yield return Look((ViewOf("dave").FocusPoint + ViewOf("bob").FocusPoint) / 2f, 0f, 35f, 10f);
            yield return Shoot("loungers");
            yield return Look((ViewOf("dave").FocusPoint + ViewOf("bob").FocusPoint) / 2f, 60f, 20f, 9f);
            yield return Shoot("loungers-side");
            Clear();
            yield return Use("alice", "lounger_left");
            yield return Use("emma", "lounger_right");
            yield return Frames(60);
            yield return Look((ViewOf("alice").FocusPoint + ViewOf("emma").FocusPoint) / 2f, 0f, 30f, 9f);
            yield return Shoot("loungers-boo-peel");

            Clear();
            yield return Use("dave", "edge_back");
            yield return Use("alice", "edge_front");
            yield return Frames(60);
            yield return Look((ViewOf("dave").FocusPoint + ViewOf("alice").FocusPoint) / 2f, -50f, 30f, 8f);
            yield return Shoot("feet-in");
            yield return Look((ViewOf("dave").FocusPoint + ViewOf("alice").FocusPoint) / 2f, 0f, 35f, 8f);
            yield return Shoot("feet-in-front");
            Clear();
            yield return Use("bob", "edge_back");
            yield return Use("clara", "edge_front");
            yield return Frames(60);
            yield return Look((ViewOf("bob").FocusPoint + ViewOf("clara").FocusPoint) / 2f, 20f, 30f, 8f);
            yield return Shoot("feet-in-dot-pip");

            Clear();
            yield return Use("alice", "table_side");
            yield return Use("emma", "table_front");
            yield return Use("clara", "pool_bar");
            yield return Frames(60);
            yield return Look((ViewOf("emma").FocusPoint + ViewOf("clara").FocusPoint) / 2f, 0f, 30f, 10f);
            yield return Shoot("bar-and-table");
            yield return Look(ViewOf("clara").FocusPoint, 30f, 25f, 7f);
            yield return Shoot("bar");
            yield return Look((ViewOf("alice").FocusPoint + ViewOf("emma").FocusPoint) / 2f, 25f, 25f, 7f);
            yield return Shoot("table");

            Clear();
            _root.CloseUp.Mode = ConfessionCamera.Always;
            Who("alice").Execute(Decision.GoTo(At("confession_booth")));
            yield return Until(() => _root.CloseUp.Active, 40f, "no close-up");
            yield return Frames(90);
            yield return Shoot("cabin-boo");
            _root.CloseUp.Mode = ConfessionCamera.Never;
            yield return Until(() => !_root.CloseUp.Active, 60f, "still in the close-up");
            yield return Look(ViewOf("alice").FocusPoint, 0f, 25f, 10f);
            yield return Shoot("cabin-outside");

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
