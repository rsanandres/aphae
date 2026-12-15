using System.Collections.Generic;
using System.Text;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class StudioSetTests
    {
        [Test]
        public void StudioLoadsFivePeopleAndPlacesTheBooth()
        {
            var studio = PlayableSetDefinition.Load("studio");
            Assert.IsNotNull(studio);
            Assert.AreEqual("studio", studio.id);
            Assert.IsNull(PlayableSetDefinition.Load("office"));

            Assert.IsTrue(PlayableSetBuilder.ValidateReachability(studio, out string error), error);

            var office = PlayableSetBuilder.CreateOffice(studio);
            Assert.IsTrue(office.IsFixedLayout);
            Assert.IsNotNull(office.StaticBlockedCells);
            Assert.AreEqual(9, office.Objects.Count, "eight seats and use points, plus the booth");
            Assert.AreEqual(5, studio.spawns.Length);
            CollectionAssert.AreEqual(new[] { "alice", "bob", "clara", "dave", "emma" }, Ids(studio));
            Assert.AreEqual(3, Simulation.DefaultCast.Length);
            var booth = Find(office, "confession_booth");
            Assert.IsNotNull(booth);
            Assert.AreEqual(OfficeObject.ConfessionBooth, booth.Type);
            Assert.IsFalse(booth.BlocksNav);
            Assert.Less(Vector2.Distance(booth.UsePoint, studio.CellToSim(65, 10)), 0.01f);
            int booths = 0;
            foreach (var obj in office.Objects)
            {
                if (obj.Type == OfficeObject.ConfessionBooth)
                {
                    booths++;
                    continue;
                }
                Assert.That(obj.Type, Is.EqualTo("desk").Or.EqualTo("couch").Or.EqualTo("coffee_machine"));
                Assert.IsFalse(obj.BlocksNav);
            }
            Assert.AreEqual(1, booths);
            Assert.AreEqual(2, studio.walkTargets.Length);
            foreach (var walk in studio.walkTargets)
            {
                Assert.IsNull(Find(office, walk.id), walk.id + " must not be a station");
                Assert.IsTrue(walk.id == "red_chair" || walk.id == "booth_entrance");
            }
        }

        [Test]
        public void OfficeStaysDraggableAndUnmasked()
        {
            var office = Office.CreateDefault();
            Assert.IsFalse(office.IsFixedLayout);
            Assert.IsNull(office.StaticBlockedCells);
            Assert.IsTrue(office.Objects[0].BlocksNav);
            Assert.IsTrue(office.Objects[0].IsMovable);
        }

        [Test]
        public void WalksToEverySeatUsePointAndBoothWithoutCrossingFurniture()
        {
            var set = PlayableSetDefinition.Load("studio");
            var sim = PlayableSetBuilder.CreateSimulation(set, 1);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            Assert.AreEqual(5, sim.Agents.Count);
            var grid = sim.Nav;

            Assert.IsFalse(grid.IsWalkable(set.CellToSim(17, 22)), "lounge cushions");
            Assert.IsFalse(grid.IsWalkable(set.CellToSim(64, 24)), "writer desk");
            Assert.IsFalse(grid.IsWalkable(set.CellToSim(65, 6)), "red chair");
            Assert.IsTrue(grid.IsWalkable(set.CellToSim(64, 15)));
            Assert.IsTrue(grid.IsWalkable(set.CellToSim(64, 35)));
            Assert.IsFalse(grid.LineClear(set.CellToSim(64, 35), set.CellToSim(64, 15)), "the desk is in the way");
            Assert.IsFalse(grid.LineClear(set.CellToSim(17, 26), set.CellToSim(17, 16)), "the sofa is in the way");

            var goals = new List<(string name, Vector2 point, OfficeObject station)>();
            foreach (var station in set.stations)
            {
                var obj = Find(sim.Office, station.id);
                Assert.IsNotNull(obj, station.id);
                Vector2 approach = set.CellToSim(station.approachCol, station.approachRow);
                Assert.Less(Vector2.Distance(obj.UsePoint, approach), 0.01f, station.id);
                goals.Add((station.id, obj.UsePoint, obj));
            }
            foreach (var walk in set.walkTargets)
                goals.Add((walk.id, set.CellToSim(walk.col, walk.row), null));

            var walked = new HashSet<string>();
            for (int g = 0; g < goals.Count; g++)
            {
                var goal = goals[g];
                var agent = sim.Agents[g % sim.Agents.Count];
                walked.Add(agent.Id);
                Assert.IsTrue(grid.IsWalkable(goal.point), goal.name);
                if (goal.station != null)
                    agent.Execute(Decision.GoTo(goal.station));
                else
                    Assert.IsTrue(agent.WalkTo(goal.point), goal.name);

                Assert.IsNotNull(agent.Path, goal.name);
                var path = new List<Vector2>(agent.Path);
                Vector2 at = agent.Position;
                foreach (Vector2 point in path)
                {
                    Assert.IsTrue(grid.LineClear(at, point), $"{goal.name} segment {at} -> {point} enters furniture");
                    at = point;
                }

                // One tick can turn a corner, so the straight line between samples is not the route.
                // Follow the path polyline and reject any piece that enters furniture.
                int waypoint = 0;
                bool arrived = false;
                for (int i = 0; i < 240 && agent.State == AgentState.Walking; i++)
                {
                    Vector2 before = agent.Position;
                    sim.Tick(0.25f);
                    AssertAlongPath(grid, path, ref waypoint, before, agent.Position, goal.name);
                }
                if (goal.station != null)
                    arrived = agent.UsingObject == goal.station;
                else
                    arrived = agent.State == AgentState.Idle && Vector2.Distance(agent.Position, goal.point) <= Config.AgentArriveDistance;
                Assert.IsTrue(arrived, $"{agent.Name} on {goal.name} ended {agent.State} at {agent.Position}, wanted {goal.point}");
                AssertStays(sim, agent, goal.station, goal.name);
            }
            Assert.AreEqual(5, walked.Count);
            CollectionAssert.AreEquivalent(new[] { "alice", "bob", "clara", "dave", "emma" }, walked);
        }

        [Test]
        public void SomeoneWalksToTheBoothConfessesAndLeaves()
        {
            var set = PlayableSetDefinition.Load("studio");
            var sim = PlayableSetBuilder.CreateSimulation(set, 1);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            OfficeObject booth = null;
            foreach (var obj in sim.Office.Objects)
                if (obj.Type == OfficeObject.ConfessionBooth)
                    booth = obj;
            Assert.IsNotNull(booth);
            Assert.AreEqual("confession_booth", booth.Id);
            Assert.IsTrue(sim.Nav.IsWalkable(booth.UsePoint), "room to stand in front of the booth");
            Assert.Less(Vector2.Distance(booth.UsePoint, set.CellToSim(65, 10)), 0.01f);

            var agent = sim.Agents[0];
            var secret = sim.Secrets.HiddenBy(agent);
            Assert.IsNotNull(secret, agent.Id);
            agent.Execute(Decision.GoTo(booth));
            Assert.IsNotNull(agent.Path, "no way to the booth");
            Vector2 at = agent.Position;
            foreach (Vector2 point in agent.Path)
            {
                Assert.IsTrue(sim.Nav.LineClear(at, point), $"booth path {at} -> {point}");
                at = point;
            }

            bool arrived = false;
            for (int i = 0; i < 400 && agent.UsingObject != booth; i++)
            {
                Assert.AreNotEqual(AgentState.Idle, agent.State, "gave up before the booth");
                sim.Tick(0.25f);
                arrived = agent.UsingObject == booth;
            }
            Assert.IsTrue(arrived, $"{agent.Name} ended {agent.State} at {agent.Position}");
            Assert.AreEqual(1, sim.Secrets.InBooth.Count);
            Assert.AreSame(agent, sim.Secrets.InBooth[0].Agent);

            bool admitted = false;
            for (int i = 0; i < 120 && !secret.Admitted; i++)
                sim.Tick(0.25f);
            admitted = secret.Admitted;
            Assert.IsTrue(admitted, "the admission was not said");

            bool left = false;
            for (int i = 0; i < 80 && (agent.UsingObject == booth || Vector2.Distance(agent.Position, booth.UsePoint) <= Config.AgentArriveDistance); i++)
                sim.Tick(0.25f);
            left = agent.UsingObject != booth && Vector2.Distance(agent.Position, booth.UsePoint) > Config.AgentArriveDistance;
            Assert.IsTrue(left, $"{agent.Name} is still at the booth, {agent.State} at {agent.Position}");
        }

        [Test]
        public void TheSameStudioSeedReplaysAllFive()
        {
            string Trace(int seed)
            {
                var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("studio"), seed);
                Assert.AreEqual(5, sim.Agents.Count);
                for (int i = 0; i < 90 * 60; i++)
                    sim.Tick(1f / 60f);
                var sb = new StringBuilder();
                foreach (var agent in sim.Agents)
                    sb.Append($"{agent.Id}:{agent.Position.x:0.00},{agent.Position.y:0.00},{agent.State};");
                return sb.ToString();
            }

            string first = Trace(42);
            foreach (string id in new[] { "alice", "bob", "clara", "dave", "emma" })
                StringAssert.Contains(id + ":", first);
            Assert.AreEqual(first, Trace(42));
            Assert.AreNotEqual(first, Trace(43));
        }

        /// <summary>
        /// The walker follows the path, and one tick may turn a corner.
        /// The straight chord between samples is shorter than that polyline,
        /// so each piece up to where they landed has to stay off the furniture.
        /// </summary>
        static void AssertAlongPath(NavGrid grid, List<Vector2> path, ref int waypoint, Vector2 before, Vector2 after, string goal)
        {
            Vector2 cursor = before;
            const float slop = 0.25f;
            while (waypoint < path.Count)
            {
                Vector2 end = path[waypoint];
                Vector2 seg = end - cursor;
                float segLen = seg.magnitude;
                if (segLen < slop)
                {
                    waypoint++;
                    continue;
                }
                Vector2 delta = after - cursor;
                float t = Mathf.Clamp01((delta.x * seg.x + delta.y * seg.y) / (segLen * segLen));
                Vector2 closest = cursor + seg * t;
                float dist = Vector2.Distance(closest, after);
                bool onThisSegment = t < 1f - 1e-4f && dist <= slop;
                if (onThisSegment || Vector2.Distance(after, end) <= slop)
                {
                    Vector2 landed = onThisSegment ? closest : end;
                    Assert.IsTrue(grid.LineClear(cursor, landed), $"{goal} stepped into furniture between {cursor} and {landed}");
                    if (!onThisSegment)
                        waypoint++;
                    return;
                }
                Assert.IsTrue(grid.LineClear(cursor, end), $"{goal} segment {cursor} -> {end} enters furniture");
                cursor = end;
                waypoint++;
            }
            Assert.Less(Vector2.Distance(cursor, after), slop, $"{goal} left its path at {after}");
            Assert.IsTrue(grid.IsWalkable(after), $"{goal} stood in furniture at {after}");
        }

        /// <summary>
        /// Arriving is not enough: someone who has to step aside on the next
        /// tick never had the place. At a station they stay until the use is
        /// finished; at a walk target they just stay.
        /// </summary>
        static void AssertStays(Simulation sim, AgentSim agent, OfficeObject station, string goal)
        {
            Vector2 at = agent.Position;
            if (station == null)
            {
                for (int i = 0; i < 80; i++)
                {
                    sim.Tick(0.25f);
                    Assert.AreEqual(AgentState.Idle, agent.State, $"{agent.Name} did not stay at {goal}");
                    Assert.AreEqual(at, agent.Position, $"{agent.Name} was moved off {goal}");
                }
                return;
            }
            bool finished = false;
            void OnFinished(AgentSim who, OfficeObject what) => finished |= who == agent && what == station;
            sim.InteractionFinished += OnFinished;
            float limit = station.InteractionDuration + 1f;
            for (float t = 0f; t < limit && !finished; t += 0.25f)
            {
                Assert.AreSame(station, agent.UsingObject, $"{agent.Name} left {goal} before finishing");
                Assert.AreEqual(at, agent.Position, $"{agent.Name} was moved off {goal}");
                sim.Tick(0.25f);
            }
            sim.InteractionFinished -= OnFinished;
            Assert.IsTrue(finished, $"{agent.Name} never finished at {goal}");
        }

        static string[] Ids(PlayableSetDefinition set)
        {
            var ids = new string[set.spawns.Length];
            for (int i = 0; i < ids.Length; i++)
                ids[i] = set.spawns[i].id;
            return ids;
        }

        static OfficeObject Find(Office office, string id)
        {
            foreach (var obj in office.Objects)
                if (obj.Id == id)
                    return obj;
            return null;
        }
    }
}
