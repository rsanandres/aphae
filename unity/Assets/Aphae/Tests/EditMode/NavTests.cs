using System.Collections.Generic;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class NavTests
    {
        static (NavGrid grid, GridPathfinder finder, Office office) Default()
        {
            var office = Office.CreateDefault();
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles());
            return (grid, new GridPathfinder(grid), office);
        }

        static void AssertPathIsClear(NavGrid grid, Vector2 from, List<Vector2> path)
        {
            Vector2 at = from;
            foreach (Vector2 point in path)
            {
                Assert.IsTrue(grid.LineClear(at, point), $"segment {at} -> {point} crosses furniture");
                at = point;
            }
        }

        static float Length(Vector2 from, List<Vector2> path)
        {
            float total = 0f;
            Vector2 at = from;
            foreach (Vector2 point in path)
            {
                total += Vector2.Distance(at, point);
                at = point;
            }
            return total;
        }

        [Test]
        public void FurnitureBlocksItsFootprintPlusTheAgentRadius()
        {
            var (grid, _, office) = Default();
            var desk = office.Objects[0]; // centre (80,50), 24x16
            Assert.IsFalse(grid.IsWalkable(desk.Position));
            Assert.IsFalse(grid.IsWalkable(desk.Position + new Vector2(0f, 12f)), "inside the grown footprint");
            Assert.IsTrue(grid.IsWalkable(desk.UsePoint), "where its user stands");
            Assert.IsTrue(grid.IsWalkable(new Vector2(160f, 100f)), "open floor");
            foreach (var obj in office.Objects)
                Assert.IsTrue(grid.IsWalkable(obj.UsePoint), obj.DisplayName + " use point");
        }

        [Test]
        public void AClearLineIsWalkedStraight()
        {
            var (_, finder, _) = Default();
            var path = finder.FindPath(new Vector2(90f, 120f), new Vector2(160f, 130f));
            Assert.AreEqual(1, path.Count);
            Assert.AreEqual(new Vector2(160f, 130f), path[0]);
        }

        [Test]
        public void ARouteGoesRoundADeskNotThroughIt()
        {
            var (grid, finder, office) = Default();
            var desk = office.Objects[0];
            Vector2 above = desk.Position + new Vector2(0f, -22f);
            Vector2 below = desk.UsePoint;
            Assert.IsFalse(grid.LineClear(above, below), "the desk is in the way");

            var path = finder.FindPath(above, below);
            Assert.IsNotNull(path);
            Assert.Greater(path.Count, 1);
            Assert.AreEqual(below, path[path.Count - 1]);
            AssertPathIsClear(grid, above, path);
            float direct = Vector2.Distance(above, below);
            Assert.Greater(Length(above, path), direct);
            Assert.Less(Length(above, path), direct + 70f, "and it is a short way round, not a tour");
        }

        [Test]
        public void ABlockedGoalEndsAtTheNearestFreeSpot()
        {
            var (grid, finder, office) = Default();
            var couch = office.Objects[3];
            var path = finder.FindPath(new Vector2(160f, 100f), couch.Position);
            Assert.IsNotNull(path);
            Vector2 end = path[path.Count - 1];
            Assert.IsTrue(grid.IsWalkable(end));
            Assert.Less(Vector2.Distance(end, couch.Position), 30f);
        }

        [Test]
        public void AWalledOffGoalHasNoPath()
        {
            var grid = new NavGrid(new Rect(10f, 10f, 300f, 160f));
            // A wall of furniture right across the floor.
            grid.Rebuild(new[] { new Rect(150f, 10f, 20f, 160f) });
            var finder = new GridPathfinder(grid);
            Assert.IsNull(finder.FindPath(new Vector2(50f, 90f), new Vector2(250f, 90f)));
            Assert.IsNotNull(finder.FindPath(new Vector2(50f, 90f), new Vector2(100f, 40f)));
        }

        [Test]
        public void RoutesChangeWhenFurnitureMoves()
        {
            var sim = new Simulation(5, spawnCast: false);
            int version = sim.Pathfinder.Version;
            Vector2 from = new Vector2(128f, 40f), to = new Vector2(128f, 150f);
            Assert.AreEqual(1, sim.Pathfinder.FindPath(from, to).Count, "nothing in the way yet");

            Assert.IsTrue(sim.Office.MoveObject(sim.Office.Objects[0], new Vector2(128f, 96f)));
            Assert.Greater(sim.Pathfinder.Version, version);
            var path = sim.Pathfinder.FindPath(from, to);
            Assert.Greater(path.Count, 1, "now it has to go round the desk");
            AssertPathIsClear(sim.Nav, from, path);
        }


        [Test]
        public void ALineEndingExactlyOnACellCornerIsStillClear()
        {
            var grid = new NavGrid(new Rect(10f, 10f, 300f, 160f));
            grid.Rebuild(new Rect[0]);
            // Ends on a corner of the 4px grid, with x and y moving in opposite senses.
            Assert.IsTrue(grid.LineClear(new Vector2(100f, 100f), new Vector2(50f, 130f)));
            Assert.IsTrue(grid.LineClear(new Vector2(100f, 100f), new Vector2(150f, 70f)));
            Assert.IsTrue(grid.LineClear(new Vector2(100f, 100f), new Vector2(150f, 130f)));
            Assert.IsTrue(grid.LineClear(new Vector2(100f, 100f), new Vector2(50f, 70f)));

            // And a blocked end is still blocked.
            grid.Rebuild(new[] { new Rect(40f, 124f, 16f, 16f) });
            Assert.IsFalse(grid.LineClear(new Vector2(100f, 100f), new Vector2(50f, 130f)));
        }
    }
}
