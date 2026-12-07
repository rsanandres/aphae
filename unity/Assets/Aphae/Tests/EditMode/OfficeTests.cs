using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class OfficeTests
    {
        [Test]
        public void DefaultOfficeFitsTheViewWithItsMargin()
        {
            var office = Office.CreateDefault();
            Assert.AreEqual(new Rect(10f, 10f, 300f, 160f), office.Bounds);
            Assert.LessOrEqual(office.Bounds.xMax + office.Margin, Config.ViewWidth);
            Assert.LessOrEqual(office.Bounds.yMax + office.Margin, Config.ViewHeight);
        }

        [Test]
        public void DefaultOfficeHasTheGodotLayout()
        {
            var office = Office.CreateDefault();
            Assert.AreEqual(4, office.Objects.Count);
            Assert.AreEqual("desk", office.Objects[0].Type);
            Assert.AreEqual(new Vector2(80f, 50f), office.Objects[0].Position);
            Assert.AreEqual(new Vector2(200f, 50f), office.Objects[1].Position);
            Assert.AreEqual("coffee_machine", office.Objects[2].Type);
            Assert.AreEqual(new Vector2(272f, 48f), office.Objects[2].Position);
            Assert.AreEqual("couch", office.Objects[3].Type);
            foreach (var obj in office.Objects)
                Assert.IsTrue(office.Bounds.Contains(obj.Position), obj.DisplayName + " is on the floor");
        }

        [Test]
        public void ObjectsCarryTheGodotNumbers()
        {
            var desk = OfficeObject.Create("desk", Vector2.zero);
            Assert.AreEqual(60f, desk.InteractionDuration);
            Assert.AreEqual(35f, desk.EffectOn(NeedType.Productivity));
            Assert.AreEqual(-5f, desk.EffectOn(NeedType.Energy));

            var couch = OfficeObject.Create("couch", Vector2.zero);
            Assert.AreEqual(30f, couch.InteractionDuration);
            Assert.AreEqual(40f, couch.EffectOn(NeedType.Energy));

            var coffee = OfficeObject.Create("coffee_machine", Vector2.zero);
            Assert.AreEqual(5f, coffee.InteractionDuration);
            Assert.AreEqual(25f, coffee.EffectOn(NeedType.Hunger));
            Assert.AreEqual(10f, coffee.EffectOn(NeedType.Energy));

            Assert.IsNull(OfficeObject.Create("teleporter", Vector2.zero));
        }

        [Test]
        public void ASeatHoldsOneOccupant()
        {
            var desk = OfficeObject.Create("desk", Vector2.zero);
            object alice = "alice", bob = "bob";
            Assert.IsTrue(desk.IsAvailable);
            Assert.IsTrue(desk.Occupy(alice));
            Assert.IsFalse(desk.IsAvailable);
            Assert.IsFalse(desk.Occupy(bob));
            desk.Release(alice);
            Assert.IsTrue(desk.Occupy(bob));
        }

        [Test]
        public void PlayerPlacementSnapsToTheTileGridAndStaysOnTheFloor()
        {
            var office = new Office();
            var added = office.AddObject("desk", new Vector2(83f, 55f));
            Assert.AreEqual(new Vector2(80f, 48f), added.Position);

            int moves = 0;
            office.ObjectMoved += _ => moves++;
            Assert.IsTrue(office.MoveObject(added, new Vector2(1000f, -50f)));
            Assert.AreEqual(new Vector2(288f, 32f), added.Position, "the nearest grid point with the whole desk on the floor");
            Assert.AreEqual(1, moves);

            Assert.IsTrue(office.RemoveObject(added));
            Assert.AreEqual(0, office.Objects.Count);
        }

        [Test]
        public void TheDefaultLayoutIsAValidPlacementForEveryObject()
        {
            var office = Office.CreateDefault();
            foreach (var obj in office.Objects)
                Assert.IsTrue(office.IsValidPlacement(obj, obj.Position), obj.DisplayName);
            Assert.AreEqual(3, office.Decorations.Count);
        }

        [Test]
        public void FurnitureCannotOverlapOrBlockAUsePoint()
        {
            var office = Office.CreateDefault();
            var deskA = office.Objects[0];
            var deskB = office.Objects[1];
            Vector2 start = deskA.Position;

            Assert.IsFalse(office.MoveObject(deskA, deskB.Position), "onto another desk");
            Assert.AreEqual(start, deskA.Position, "a refused move changes nothing");

            // Directly in front of desk B is where its user stands.
            Assert.IsFalse(office.IsValidPlacement(deskA, deskB.UsePoint));
            Assert.IsFalse(office.MoveObject(deskA, new Vector2(24f, 152f)), "onto the plant");
            Assert.IsTrue(office.MoveObject(deskA, new Vector2(128f, 96f)), "an open patch of floor");
            Assert.AreEqual(new Vector2(128f, 96f), deskA.Position);
        }

        [Test]
        public void ObjectsAreUsedFromJustInFront()
        {
            var desk = OfficeObject.Create("desk", new Vector2(80f, 50f));
            Assert.AreEqual(new Vector2(80f, 66f), desk.UsePoint);
            Assert.AreEqual(new Rect(68f, 42f, 24f, 16f), desk.Footprint);
            Assert.IsFalse(desk.Footprint.Contains(desk.UsePoint));
        }

        [Test]
        public void DayNightIsNeutralAtNoonAndBlueAtNight()
        {
            Assert.AreEqual(Color.white, DayNight.Tint(12f));
            Color night = DayNight.Tint(23f);
            Assert.Less(night.r, night.b);
            Assert.AreEqual(night, DayNight.Tint(2f));
            Color evening = DayNight.Tint(18.5f); // halfway from day to dusk
            Assert.AreEqual(0.975f, evening.r, 0.001f);
            Assert.AreEqual(8f, DayNight.HourOf(GameClock.StartMinutes), 0.001f);
        }

        [Test]
        public void DarknessFallsThroughTheEveningAndLiftsAtDawn()
        {
            Assert.AreEqual(0f, DayNight.Darkness(12f));
            Assert.AreEqual(0f, DayNight.Darkness(17f));
            Assert.AreEqual(0.5f, DayNight.Darkness(19.5f), 0.001f);
            Assert.AreEqual(1f, DayNight.Darkness(23f));
            Assert.AreEqual(1f, DayNight.Darkness(3f));
            Assert.AreEqual(0.5f, DayNight.Darkness(6f), 0.001f);
        }


        [Test]
        public void SnappingRoundsHalfTilesUpAsTheGodotOfficeDoes()
        {
            // snappedi(8, 16) is 16 in Godot, and every band is 16 wide.
            Assert.AreEqual(new Vector2(16f, 48f), Office.SnapToGrid(new Vector2(8f, 40f)));
            Assert.AreEqual(new Vector2(32f, 0f), Office.SnapToGrid(new Vector2(24f, 7f)));
            Assert.AreEqual(new Vector2(80f, 112f), Office.SnapToGrid(new Vector2(72f, 104f)));
            Assert.AreEqual(new Vector2(16f, 16f), Office.SnapToGrid(new Vector2(23.9f, 23.9f)));
            Assert.AreEqual(new Vector2(0f, -16f), Office.SnapToGrid(new Vector2(-8f, -24f)));
        }
    }
}
