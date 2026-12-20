using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class RoomTests
    {
        TestStage _stage;
        Simulation _sim;
        OfficeView _office;

        [SetUp]
        public void SetUp()
        {
            _stage = new TestStage();
            _stage.Styles.Apply(0);
            _sim = new Simulation(1);
            _office = _stage.BuildOffice(_sim);
        }

        [TearDown]
        public void TearDown() => _stage.Dispose();

        [Test]
        public void EveryOfficeObjectHasAViewAtItsMappedPosition()
        {
            Assert.AreEqual(_sim.Office.Objects.Count, _office.ObjectViewCount);
            foreach (var obj in _sim.Office.Objects)
            {
                var view = _office.ViewOf(obj);
                Assert.IsNotNull(view, obj.DisplayName);
                Assert.AreEqual(WorldSpace.ToUnity(obj.Position), view.transform.position);
                Assert.IsNotNull(view.UseAnchor, obj.DisplayName + " use anchor");

                var box = view.GetComponent<BoxCollider>();
                Assert.AreEqual(WorldSpace.Units(obj.Size.x), box.size.x, 0.0001f);
                Assert.AreEqual(WorldSpace.Units(obj.Size.y), box.size.z, 0.0001f);
            }
        }

        [Test]
        public void ViewsFollowAMovedObject()
        {
            var desk = _sim.Office.Objects[0];
            _sim.Office.MoveObject(desk, new Vector2(128f, 96f));
            Assert.AreEqual(WorldSpace.ToUnity(desk.Position), _office.ViewOf(desk).transform.position);
        }

        [Test]
        public void TheRoomHasFourWallsFacingOutward()
        {
            var room = _office.Room;
            Assert.AreEqual(18.75f, room.Width, 0.0001f);
            Assert.AreEqual(10f, room.Depth, 0.0001f);
            Assert.AreEqual(4, room.Walls.Count);
            foreach (var wall in room.Walls)
            {
                Vector3 fromCentre = wall.Root.position - room.transform.position;
                Assert.Greater(Vector3.Dot(wall.Outward, fromCentre.normalized), 0.99f, wall.Name);
            }
            Assert.AreEqual(3, room.SkyCards.Count, "three windows");
            Assert.AreEqual(3, room.Lamps.Count, "a floor lamp and two desk lamps");
        }

        [Test]
        public void AWallDropsToItsStub()
        {
            var wall = _office.Room.Walls[1];
            Assert.IsTrue(wall.Upper.gameObject.activeSelf);
            _office.Room.SnapWall(1, true);
            Assert.IsFalse(wall.Upper.gameObject.activeSelf);
            _office.Room.SnapWall(1, false);
            Assert.IsTrue(wall.Upper.gameObject.activeSelf);
            Assert.AreEqual(1f, wall.Upper.localScale.y, 0.0001f);
        }

        [Test]
        public void AMonitorLightsUpWhileItsDeskIsInUse()
        {
            var view = _office.ViewOf(_sim.Office.Objects[0]);
            var screen = view.transform.Find("Screen").GetComponent<StyledRenderer>();
            Assert.AreEqual(SurfaceKind.Opaque, screen.Kind);
            view.SetInUse(true);
            Assert.AreEqual(SurfaceKind.Glow, screen.Kind);
            Assert.AreEqual(Palette.ScreenOn, screen.Color);
            view.SetInUse(false);
            Assert.AreEqual(Palette.ScreenOff, screen.Color);
        }

        [Test]
        public void LampsComeOnInTheEveningAndTheClockKeepsTime()
        {
            var room = _office.Room;
            _office.ApplyTimeOfDay(); // 08:00
            foreach (var lamp in room.Lamps)
                Assert.AreEqual(0f, lamp.Light.intensity, "lamps are off in the morning");
            Assert.AreEqual(0f, _office.Darkness);

            _sim.Clock.SetSpeed(3);
            _sim.Tick((21f - 8f) * 60f / 3f); // run to 21:00
            _office.ApplyTimeOfDay();
            Assert.AreEqual(21, _sim.Clock.Hours);
            foreach (var lamp in room.Lamps)
                Assert.Greater(lamp.Light.intensity, 1f, "lamps are on at night");
            Assert.Greater(_office.Darkness, 0.7f);

            // 21:00 puts the hour hand three quarters of the way round.
            var hour = room.transform.Find("Wall North/Upper/Hands/Hour");
            // (a clockwise turn is negative here, so -270 degrees reads back as 90)
            Assert.AreEqual(90f, hour.localEulerAngles.z, 0.5f);
        }
    }
}
