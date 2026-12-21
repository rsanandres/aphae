using System.Collections;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class StoryPictures : SetRoomTests
    {
        protected override string SetId => "story_room";

        // A signed separating-axis margin in pixels. A positive value certifies
        // a strip of empty screen between the two projected meshes.
        static float ProjectedGap(Camera camera, MeshFilter hand, MeshFilter beak)
        {
            Vector2[] Screen(MeshFilter part) => part.sharedMesh.vertices.Select(v =>
                (Vector2)camera.WorldToScreenPoint(part.transform.TransformPoint(v))).ToArray();
            var a = Screen(hand);
            var b = Screen(beak);
            float best = float.NegativeInfinity;
            for (int i = 0; i < 72; i++)
            {
                float angle = i * Mathf.PI / 36;
                Vector2 axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float max = float.NegativeInfinity, min = float.PositiveInfinity;
                foreach (var v in a) max = Mathf.Max(max, Vector2.Dot(v, axis));
                foreach (var v in b) min = Mathf.Min(min, Vector2.Dot(v, axis));
                best = Mathf.Max(best, min - max);
            }
            return best;
        }

        [UnityTest]
        public IEnumerator WhisperViews()
        {
            bool pictures = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("APHAE_SHOTS"));
            if (pictures) AskForAFolder();
            Open();
            Sim.Clock.SetSpeed(0);
            var boo = ViewOf("alice");
            var dot = ViewOf("bob");
            var set = _root.Sets.ActiveDefinition;
            boo.Agent.Position = set.WorldXZToSim(Config.TalkDistance / 32, -1);
            dot.Agent.Position = set.WorldXZToSim(-Config.TalkDistance / 32, -1);
            Assert.IsTrue(Sim.Conversations.TryStart(boo.Agent, dot.Agent));
            boo.Snap();
            dot.Snap();
            var hand = boo.GetComponentsInChildren<MeshFilter>().Single(m => m.name == VelvetCharacter.RightHandPart("alice"));
            var beak = dot.GetComponentsInChildren<MeshFilter>().Single(m => m.name == VelvetCharacter.MouthPart("bob"));
            yield return Frames(50);
            foreach (var look in new[] { "Night", "Paper" })
            foreach (var yaw in new[] { 0, 150, 165, 180, 195 })
            {
                _root.Sets.SelectLook(look);
                if (yaw == 0) _root.Sets.ApplySavedView(true);
                else yield return Look((boo.FocusPoint + dot.FocusPoint) / 2 + Vector3.up * .42f, yaw, yaw == 180 ? 42 : 30, 6);
                yield return Frames(35);
                boo.Whisper(dot.Agent, 2);
                dot.Whisper(boo.Agent, 2);
                float entry = float.PositiveInfinity, held = entry, exit = entry;
                for (int i = 0; i < 155; i++)
                {
                    yield return null;
                    float gap = ProjectedGap(View, hand, beak);
                    if (i < 30) entry = Mathf.Min(entry, gap);
                    else if (i < 115) held = Mathf.Min(held, gap);
                    else exit = Mathf.Min(exit, gap);
                    if (pictures && i == 86) yield return Shoot($"{look}-pair-{yaw}");
                }
                Debug.Log($"PAIR {look} {yaw} {entry:F2} {held:F2} {exit:F2}");
                Assert.Greater(held, yaw == 0 ? 6f : 12f, $"{look} {yaw} hand over beak");
                Assert.Greater(Mathf.Min(entry, exit), 0, $"{look} {yaw} transition");
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator StoryTableCamera()
        {
            AskForAFolder();
            Open();
            _root.CloseUp.Mode = ConfessionCamera.Never;
            string[] seats = { "table_right", "table_back", "table_left", "table_front_left", "table_front_right" };
            bool pitched = false;
            Sim.Activities.Pitched += _ => pitched = true;
            for (int i = 0; i < seats.Length; i++)
            {
                Sim.Agents[i].Position = At(seats[i]).UsePoint;
                Sim.Agents[i].Execute(Decision.GoTo(At(seats[i])));
            }
            yield return Until(() => Sim.Agents.All(a => a.UsingObject != null), 20f, "not all seated");
            yield return Frames(20);
            var centre = _root.AgentViews.Select(v => v.FocusPoint).Aggregate((a, b) => a + b) / 5;
            yield return Look(centre, 0f, 38f, 13f);
            yield return Until(() => pitched, 30f, "no pitch");
            yield return Frames(40);
            yield return Shoot("pitch");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator StoryBoothCamera()
        {
            AskForAFolder();
            Open();
            _root.CloseUp.Mode = ConfessionCamera.Always;
            Who("alice").Execute(Decision.GoTo(At("confession_booth")));
            yield return Until(() => _root.CloseUp.Active, 40f, "no close-up");
            yield return Frames(90);
            foreach (var look in new[] { "Night", "Paper" })
            {
                _root.Sets.SelectLook(look);
                yield return Shoot(look + "-close");
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator StoryCastPictures()
        {
            AskForAFolder();
            Open();
            yield return Frames(4);
            Sim.Clock.SetSpeed(0);
            _root.Hud.Canvas.enabled = false;
            var wall = Object.FindFirstObjectByType<CardWallView>();
            var cards = Sim.Activities.Cards;
            foreach (var v in _root.AgentViews)
            {
                v.enabled = false;
                v.transform.position = Vector3.down * 10;
            }
            string[] stations = { "table_right", "table_right", "wall_right", "wall_right", "wall_right", "writer_desk_1", "pouf_left", "confession_booth", "coffee_bar" };
            string[] names = { "Pitch", "Answer", "Pin", "Move", "Stare", "Stuck", "Drink", "Booth", "Coffee" };
            float[] yaw = { 38, 38, 22, 22, 52, 52, -45, 0, 68 };
            foreach (var v in _root.AgentViews)
            {
                var a = (VelvetCharacter)v.Visual;
                string id = v.Agent.Id;
                for (int j = 0; j < stations.Length; j++)
                {
                    if (j == 8 && id != "alice") continue;
                    Stage.TryGetUsePose(At(stations[j]), out var at, out var forward, out var pose);
                    v.transform.SetPositionAndRotation(at - (pose.IsSeated() ? Vector3.up * a.HipHeight * 1.45f : Vector3.zero), Quaternion.LookRotation(forward));
                    a.SetPose(pose);
                    a.SetMood(j == 8 ? VelvetMood.Sad : VelvetMood.Annoyed);
                    a.SetSpeaking(j < 2);
                    a.ReadStory(At(stations[j]), j == 5);
                    if (j == 0) a.Pitch();
                    if (j == 1) a.Answer(PitchAnswer.ShootsDown);
                    Card card = null;
                    if (j == 2 || j == 3)
                    {
                        if (j == 2)
                            card = cards.Pin(id, new RunRandom(14));
                        else
                        {
                            card = cards.All.OrderBy(c => Mathf.Abs(wall.PlaceAt(c.Place).x + 6.55f)).First();
                            cards.Move(card, "other", new RunRandom(14));
                        }
                        wall.Carry(a, card, j == 2);
                    }
                    string stroke = j == 2 ? "Pin" : "Carry";
                    int frames = j switch { 0 => 39, 1 => 35, 2 => 68, 3 => 73, 6 => 99, _ => 90 };
                    if ((j == 2 || j == 3) && id == "clara")
                    {
                        yield return Look(at + Vector3.left * .94f + Vector3.up * 1.48f, yaw[j], 18, 7.5f);
                        for (int frame = 0; frame < 35; frame++) a.Tick(1f / 60, 1f / 60);
                        yield return Shoot($"{stroke}-start");
                        frames -= 35;
                    }
                    for (int i = 0; i < frames; i++) a.Tick(1f / 60, 1f / 60);
                    yield return Look(at + (j == 2 || j == 3 ? Vector3.left * .68f : Vector3.zero) + Vector3.up * (j == 7 ? .55f : pose.IsSeated() ? .48f : 1.05f), yaw[j], j == 7 ? 12 : 22, 6);
                    foreach (var look in new[] { "Night", "Paper" })
                    {
                        _root.Sets.SelectLook(look);
                        yield return Shoot($"{look}-{names[j]}-{id}");
                    }
                    if ((j == 2 || j == 3) && id == "clara")
                    {
                        yield return Look(at + Vector3.left * .94f + Vector3.up * 1.48f, yaw[j], 18, 7.5f);
                        yield return Shoot($"{stroke}-mid");
                        for (int k = 0; k < 4; k++)
                        {
                            for (int frame = 0; frame < 18; frame++) a.Tick(1f / 60, 1f / 60);
                            yield return Shoot($"{stroke}-{k}");
                        }
                    }
                    if (card != null)
                    {
                        a.ReadStory(null, false);
                        if (j == 2) cards.TakeDown(card);
                        else cards.PutBack(card);
                        yield return Frames(35);
                    }
                }
                v.transform.position = Vector3.down * 10;
            }
        }
    }
}
