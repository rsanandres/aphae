using Aphae.Core;
using Aphae.Game;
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
            office.MoveObject(added, new Vector2(1000f, -50f));
            Assert.IsTrue(office.Bounds.Contains(added.Position) || added.Position.x == office.Bounds.xMax);
            Assert.AreEqual(0f, added.Position.x % Config.TileSize);
            Assert.AreEqual(1, moves);

            Assert.IsTrue(office.RemoveObject(added));
            Assert.AreEqual(0, office.Objects.Count);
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
        public void RoomIsDrawnFromThePalette()
        {
            var room = SpriteFactory.DrawRoom(Office.CreateDefault());
            Assert.AreEqual(Config.ViewWidth, room.Width);
            Assert.AreEqual(Config.ViewHeight, room.Height);
            Assert.AreEqual(Palette.FloorBase, room.Get(20, 20));      // first checker cell
            Assert.AreEqual(Palette.FloorAlt, room.Get(50, 20));       // its neighbour
            Assert.AreEqual(Palette.WallFace, room.Get(100, 5));       // wall face along the top
            Assert.AreEqual(Palette.WallTop, room.Get(100, 1));
            Assert.AreEqual(Palette.Baseboard, room.Get(8, 100));      // left baseboard
            Assert.AreEqual(Palette.Outline, room.Get(6, 100));        // room outline
            Assert.AreEqual(0f, room.Get(2, 100).a);                   // the void outside
        }

        [Test]
        public void FurnitureSpritesAreOutlinedAndPointFiltered()
        {
            foreach (string type in OfficeObject.KnownTypes)
            {
                var model = OfficeObject.Create(type, Vector2.zero);
                var canvas = SpriteFactory.DrawObject(type);
                Assert.AreEqual(model.Size.x + 2, canvas.Width, type);
                Assert.AreEqual(model.Size.y + 2, canvas.Height, type);

                var sprite = canvas.ToSprite(type);
                Assert.AreEqual(FilterMode.Point, sprite.texture.filterMode, type);
                Assert.AreEqual(16f, sprite.pixelsPerUnit, type);
                Object.DestroyImmediate(sprite.texture);
                Object.DestroyImmediate(sprite);
            }

            var desk = SpriteFactory.DrawDesk();
            Assert.AreEqual(Palette.Blue, desk.Get(10, 1));     // the monitor, shifted by the outline
            Assert.AreEqual(Palette.Outline, desk.Get(10, 0));  // outline above it
            Assert.AreEqual(Palette.WoodLight, desk.Get(5, 3)); // desk top edge
        }
    }
}
