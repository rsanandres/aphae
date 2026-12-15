using System;
using System.Linq;
using System.Text;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>Velvet, the piano bar: its seats, its stage, its floor, and days spent in it.</summary>
    public class VelvetSetTests
    {
        const float Frame = 1f / 60f;
        const int Day = 60 * 1440;

        static PlayableSetDefinition Velvet() => PlayableSetDefinition.Load("velvet");
        static Simulation Open(int seed) => PlayableSetBuilder.CreateSimulation(Velvet(), seed);

        static Simulation Quiet()
        {
            var sim = Open(1);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        [Test]
        public void FivePeopleAndEveryKindOfStation()
        {
            var set = Velvet();
            Assert.AreEqual("Velvet", set.displayName);
            CollectionAssert.AreEqual(PersonalityProfile.CastIds, set.spawns.Select(s => s.id));
            Assert.IsTrue(PlayableSetBuilder.ValidateReachability(set, out string error), error);

            var office = PlayableSetBuilder.CreateOffice(set);
            Assert.AreEqual(set.stations.Length, office.Objects.Count, "every station is of a kind the sim knows");
            string[] Of(string type) => office.Objects.Where(o => o.Type == type).Select(o => o.Id).ToArray();
            CollectionAssert.AreEquivalent(new[] { "microphone", "piano" }, Of("desk"));
            Assert.AreEqual(6, Of("coffee_machine").Length, "the bar stools");
            Assert.AreEqual(6, Of("couch").Length, "two stools at each of three tables");
            Assert.AreEqual(1, Of(OfficeObject.ConfessionBooth).Length);
        }

        [Test]
        public void TableStoolsComeInFacingPairsAndBarStoolsFaceTheCounter()
        {
            var set = Velvet();
            for (int table = 1; table <= 3; table++)
            {
                SetStationData a = set.FindStation($"table_{table}a"), b = set.FindStation($"table_{table}b");
                Vector2 aToB = new Vector2(b.useWorldX - a.useWorldX, b.useWorldZ - a.useWorldZ).normalized;
                Assert.Less(Vector2.Distance(aToB, new Vector2(a.facingX, a.facingZ)), 0.01f, a.id);
                Assert.Less(Vector2.Distance(-1f * aToB, new Vector2(b.facingX, b.facingZ)), 0.01f, b.id);
            }
            foreach (var stool in set.stations.Where(s => s.kind == "coffee_machine"))
                Assert.AreEqual(1f, stool.facingZ, stool.id + " faces the back of the room, where the counter is");
        }

        [Test]
        public void EverybodyReachesEveryStationStaysAndFinishes()
        {
            var sim = Quiet();
            foreach (var agent in sim.Agents)
            {
                foreach (var station in sim.Office.Objects)
                {
                    string what = $"{agent.Name} at {station.Id}";
                    agent.Execute(Decision.GoTo(station));
                    Assert.IsNotNull(agent.Path, what);
                    Vector2 at = agent.Position;
                    foreach (Vector2 point in agent.Path)
                    {
                        Assert.IsTrue(sim.Nav.LineClear(at, point), $"{what}: {at} to {point} goes through something");
                        at = point;
                    }
                    for (int i = 0; i < 20 * 60 && agent.State == AgentState.Walking; i++)
                        sim.Tick(Frame);
                    Assert.AreSame(station, agent.UsingObject, what);
                    Assert.Less(Vector2.Distance(agent.Position, station.UsePoint), Config.AgentArriveDistance, what);

                    bool finished = false;
                    void OnFinished(AgentSim who, OfficeObject used) => finished |= who == agent && used == station;
                    sim.InteractionFinished += OnFinished;
                    for (int i = 0; i < (station.InteractionDuration + 1f) * 60f && agent.UsingObject == station; i++)
                        sim.Tick(Frame);
                    sim.InteractionFinished -= OnFinished;
                    Assert.IsTrue(finished, what + " left before the end");
                }
            }
        }

        /// <summary>The stage is as high as their knees, so the only way on is by the steps.</summary>
        [Test]
        public void TheStageIsClimbedOneStepAtATime()
        {
            var set = Velvet();
            var office = PlayableSetBuilder.CreateOffice(set);
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles(), office.StaticBlockedCells);
            float stage = set.FindStation("microphone").useWorldY;
            Assert.Greater(stage, 0.4f);
            Assert.AreEqual(stage, set.FloorElevationAt(office.Objects.Single(o => o.Id == "microphone").UsePoint), 0.001f, "the singer stands on the stage");
            Assert.AreEqual(stage, set.FloorElevationAt(office.Objects.Single(o => o.Id == "piano").UsePoint), 0.001f);

            int stepped = 0;
            for (int row = 0; row < grid.Rows; row++)
            {
                for (int col = 0; col < grid.Columns; col++)
                {
                    var cell = new Vector2Int(col, row);
                    if (!grid.IsFree(cell))
                        continue;
                    foreach (var way in new[] { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, -1) })
                    {
                        if (!grid.LineClear(grid.CentreOf(cell), grid.CentreOf(cell + way)))
                            continue;
                        float rise = Mathf.Abs(set.FloorElevationAt(grid.CentreOf(cell)) - set.FloorElevationAt(grid.CentreOf(cell + way)));
                        Assert.LessOrEqual(rise, stage * 0.55f, $"a jump between {cell} and {cell + way}");
                        stepped += rise > 0.01f ? 1 : 0;
                    }
                }
            }
            Assert.Greater(stepped, 0, "there is a way up");
        }

        [Test]
        public void ThePianoTheTablesAndTheBarAreInTheWay()
        {
            var set = Velvet();
            var office = PlayableSetBuilder.CreateOffice(set);
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles(), office.StaticBlockedCells);
            // Middles of the furniture as measured in the room model, mirrored in X like everything in the set data.
            foreach (var (name, x, z) in new[]
            {
                ("piano", 6.4f, 3f), ("piano bench", 6.41f, 1.49f), ("microphone stand", 4.3f, 0.72f),
                ("counter", -3.4f, 1.47f), ("counter, left end", 1.9f, 1.47f), ("behind the bar", -3.4f, 3.1f), ("booth", 2.82f, 4.28f),
                ("left table", 6.445f, -3.165f), ("middle table", 0.805f, -3.165f), ("right table", -5.675f, -3.165f),
                ("first bar stool", 1.1f, -0.33f), ("last bar stool", -7.9f, -0.33f),
            })
                Assert.IsFalse(grid.IsWalkable(set.WorldXZToSim(x, z)), name);
        }

        // Where the view draws them: on the seat while using something, else where they stand.
        static Vector2 Drawn(PlayableSetDefinition set, AgentSim agent)
        {
            var seat = set.FindStation(agent.UsingObject?.Id);
            if (seat != null)
                return new Vector2(seat.useWorldX, seat.useWorldZ);
            return set.SimToWorldXZ(agent.Position);
        }

        [Test]
        public void OverThreeDaysNobodyOverlapsGetsStuckOrGoesWithout([Values(1, 2, 3, 4)] int seed)
        {
            var set = Velvet();
            var sim = Open(seed);
            // A little under a head across: closer than this and two people are drawn inside each other.
            float headAcross = 11f / set.grid.pixelsPerUnit;
            int talks = 0, uses = 0;
            sim.InteractionFinished += (_, __) => uses++;
            sim.Conversations.Started += _ => talks++;
            var walking = new int[sim.Agents.Count];
            var inside = new int[sim.Agents.Count, sim.Agents.Count];
            var lastUse = sim.Agents.ToDictionary(a => a, _ => 0);
            int step = 0;
            sim.InteractionFinished += (agent, _) => lastUse[agent] = step;
            for (; step < Day * 3; step++)
            {
                sim.Tick(Frame);
                for (int i = 0; i < sim.Agents.Count; i++)
                {
                    var agent = sim.Agents[i];
                    Assert.IsTrue(sim.Nav.IsWalkable(agent.Position), $"{agent.Name} is in the furniture at {agent.Position}");
                    walking[i] = agent.State == AgentState.Walking ? walking[i] + 1 : 0;
                    Assert.Less(walking[i], 15 * 60, $"{agent.Name} has walked for 15 seconds");
                }
                for (int i = 0; i < sim.Agents.Count; i++)
                {
                    var a = sim.Agents[i];
                    for (int j = i + 1; j < sim.Agents.Count; j++)
                    {
                        // People pass each other on the way. Nobody stops there, bar the one step before they move aside.
                        var b = sim.Agents[j];
                        bool passing = a.State == AgentState.Walking || b.State == AgentState.Walking;
                        inside[i, j] = !passing && Vector2.Distance(Drawn(set, a), Drawn(set, b)) < headAcross ? inside[i, j] + 1 : 0;
                        Assert.LessOrEqual(inside[i, j], 2, $"{a.Name} {a.State} is inside {b.Name} {b.State}");
                    }
                }
                if (step % 60 != 0)
                    continue;
                foreach (var a in sim.Agents)
                {
                    Assert.Less(step - lastUse[a], 60 * 60 * 14, $"{a.Name} has used nothing for 14 hours");
                    foreach (var need in NeedTypes.Core)
                        Assert.Greater(a.Needs.Get(need), 10f, $"{a.Name}: {need}");
                }
            }
            Assert.Greater(talks, 15);
            Assert.Greater(uses, 150);
        }

        [Test]
        public void SecretsStillComeOut()
        {
            int exposed = 0, admitted = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var sim = Open(seed);
                sim.Secrets.Exposed += _ => exposed++;
                sim.Secrets.Admitted += _ => admitted++;
                for (int i = 0; i < Day * 5; i++)
                    sim.Tick(Frame);
            }
            // About one a day in the measurements of unity/SECRET_PACING.md.
            Assert.That(exposed, Is.InRange(8, 40));
            Assert.Greater(admitted, 10);
        }

        [Test]
        public void TheSameSeedReplaysTheSameNight()
        {
            string Trace(int seed)
            {
                var sim = Open(seed);
                var trace = new StringBuilder();
                sim.Conversations.LineSpoken += (_, speaker, __, line, ___, ____) => trace.Append(speaker.Id).Append(line);
                for (int i = 0; i < Day; i++)
                {
                    sim.Tick(Frame);
                    if (i % 300 == 0)
                        foreach (var agent in sim.Agents)
                            trace.Append($"{agent.Position.x:0.000},{agent.Position.y:0.000},{agent.State};");
                }
                return trace.ToString();
            }

            string first = Trace(42);
            Assert.IsTrue(first == Trace(42));
            Assert.IsFalse(first == Trace(43));
        }

        /// <summary>The whole room, from the top of the back wall to the front edge, in a 16:9 and a 16:10 window.</summary>
        [Test]
        public void TheDefaultViewHoldsTheWholeRoom([Values(16f / 9f, 16f / 10f)] float aspect)
        {
            var cam = Velvet().camera;
            Assert.AreEqual(0f, cam.defaultYaw);
            double pitch = cam.defaultPitch * Math.PI / 180.0;
            float half = (float)Math.Tan(cam.fieldOfView * Math.PI / 360.0), cos = (float)Math.Cos(pitch), sin = (float)Math.Sin(pitch);
            foreach (float x in new[] { -9.69f, 9.69f })
            {
                foreach (var (y, z) in new[] { (-0.7f, -5.32f), (0.47f, -5.18f), (4.08f, 5.22f), (0f, 5f) })
                {
                    float up = y - cam.focusY, away = z - cam.focusZ;
                    float depth = cam.defaultDistance + away * cos - up * sin;
                    float height = up * cos + away * sin;
                    Assert.Less(Mathf.Abs(x - cam.focusX) / (depth * half * aspect), 0.98f, $"cut off at the side: {x}, {y}, {z}");
                    Assert.Less(Mathf.Abs(height) / (depth * half), 0.9f, $"cut off at the top or bottom: {x}, {y}, {z}");
                }
            }
        }
    }
}
