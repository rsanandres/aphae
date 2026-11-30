using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class WorldSpaceTests
    {
        [Test]
        public void TheFloorIsCentredOnTheOriginAtSixteenPixelsPerUnit()
        {
            Rect floor = Office.CreateDefault().Bounds;
            Assert.AreEqual(Vector3.zero, WorldSpace.ToUnity(floor.center));
            Assert.AreEqual(new Vector3(-9.375f, 0f, 5f), WorldSpace.ToUnity(new Vector2(floor.xMin, floor.yMin)));
            Assert.AreEqual(new Vector3(9.375f, 0f, -5f), WorldSpace.ToUnity(new Vector2(floor.xMax, floor.yMax)));
            Assert.AreEqual(2.5f, WorldSpace.Units(Config.AgentMoveSpeed));
        }

        [Test]
        public void DownTheGodotScreenIsTowardTheCamera()
        {
            // Sim y grows downward; in the scene that is -Z, away from the back wall.
            Vector3 upper = WorldSpace.ToUnity(new Vector2(100f, 40f));
            Vector3 lower = WorldSpace.ToUnity(new Vector2(100f, 140f));
            Assert.Greater(upper.z, lower.z);
            Assert.AreEqual(upper.x, lower.x);
            Assert.AreEqual(new Vector3(0f, 0f, -1f), WorldSpace.Direction(Vector2.up));
            Assert.AreEqual(new Vector3(1f, 0f, 0f), WorldSpace.Direction(Vector2.right));
        }

        [Test]
        public void SimAndSceneCoordinatesRoundTrip()
        {
            foreach (var p in new[] { new Vector2(80f, 50f), new Vector2(272f, 48f), new Vector2(10f, 170f) })
            {
                Vector2 back = WorldSpace.ToSim(WorldSpace.ToUnity(p, 1.5f));
                Assert.AreEqual(p.x, back.x, 0.0001f);
                Assert.AreEqual(p.y, back.y, 0.0001f);
            }
        }
    }
}
