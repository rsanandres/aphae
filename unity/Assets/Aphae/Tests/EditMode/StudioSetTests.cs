using System.Collections.Generic;
using System.Text;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class StudioSetTests
    {
        [Test]
        public void StudioIsTheOnlyPlayableSetAndTheBoothIsJustAWalk()
        {
            var studio = PlayableSetDefinition.Load("studio");
            Assert.IsNotNull(studio);
            Assert.IsNull(PlayableSetDefinition.Load("velvet"));
            Assert.IsNull(PlayableSetDefinition.Load("arcade"));
            Assert.IsNull(PlayableSetDefinition.Load("pool"));
            Assert.IsNull(PlayableSetDefinition.Load("office"));
            Assert.AreEqual(PlayableSetController.DefaultSetId, "studio");

            Assert.IsTrue(PlayableSetBuilder.ValidateReachability(studio, out string error), error);

            var office = PlayableSetBuilder.CreateOffice(studio);
            Assert.IsTrue(office.IsFixedLayout);
            Assert.IsNotNull(office.StaticBlockedCells);
            Assert.AreEqual(8, office.Objects.Count, "more seats and use points than the five people");
            Assert.AreEqual(5, studio.spawns.Length);
            CollectionAssert.AreEqual(new[] { "alice", "bob", "clara", "dave", "emma" }, Ids(studio));
            Assert.AreEqual(3, Simulation.DefaultCast.Length);
            foreach (var obj in office.Objects)
            {
                Assert.That(obj.Type, Is.EqualTo("desk").Or.EqualTo("couch").Or.EqualTo("coffee_machine"));
                string id = (obj.Id ?? "").ToLowerInvariant();
                Assert.IsFalse(id.Contains("booth") || id.Contains("confession") || id.Contains("secret"), obj.Id);
                Assert.IsFalse(obj.BlocksNav);
            }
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
            }
            Assert.AreEqual(5, walked.Count);
            CollectionAssert.AreEquivalent(new[] { "alice", "bob", "clara", "dave", "emma" }, walked);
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
                float t = Mathf.Clamp01(Vector2.Dot(after - cursor, seg) / (segLen * segLen));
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
