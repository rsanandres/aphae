using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The office floor: its bounds and the objects on it. Port of the data
    /// side of scenes/world/office.gd; coordinates are world pixels with y
    /// pointing down.
    /// </summary>
    public sealed class Office
    {
        public float Margin { get; } = Config.OfficeMargin;
        public float Width { get; } = Config.DesktopOfficeWidth;
        public float Height { get; } = Config.DesktopOfficeHeight;

        readonly List<OfficeObject> _objects = new List<OfficeObject>();
        public IReadOnlyList<OfficeObject> Objects => _objects;

        public event Action<OfficeObject> ObjectAdded;
        public event Action<OfficeObject> ObjectRemoved;
        public event Action<OfficeObject> ObjectMoved;

        /// <summary>The walkable floor.</summary>
        public Rect Bounds => new Rect(Margin, Margin, Width, Height);

        /// <summary>The office as scenes/world/office.tscn lays it out.</summary>
        public static Office CreateDefault()
        {
            var office = new Office();
            office.Place("desk", new Vector2(80f, 50f));
            office.Place("desk", new Vector2(200f, 50f));
            office.Place("coffee_machine", new Vector2(272f, 48f));
            office.Place("couch", new Vector2(248f, 144f));
            return office;
        }

        /// <summary>Put an object at an exact position.</summary>
        public OfficeObject Place(string type, Vector2 position)
        {
            var obj = OfficeObject.Create(type, position);
            if (obj == null)
                return null;
            _objects.Add(obj);
            ObjectAdded?.Invoke(obj);
            return obj;
        }

        /// <summary>Add an object the way the player does: snapped to the tile grid.</summary>
        public OfficeObject AddObject(string type, Vector2 position) => Place(type, SnapToGrid(position));

        public bool RemoveObject(OfficeObject obj)
        {
            if (!_objects.Remove(obj))
                return false;
            ObjectRemoved?.Invoke(obj);
            return true;
        }

        /// <summary>Move an object, snapped to the grid and kept on the floor.</summary>
        public void MoveObject(OfficeObject obj, Vector2 position)
        {
            Vector2 snapped = SnapToGrid(ClampInside(position));
            if (snapped == obj.Position)
                return;
            obj.Position = snapped;
            ObjectMoved?.Invoke(obj);
        }

        public Vector2 ClampInside(Vector2 p)
        {
            Rect b = Bounds;
            return new Vector2(Mathf.Clamp(p.x, b.xMin, b.xMax), Mathf.Clamp(p.y, b.yMin, b.yMax));
        }

        public static Vector2 SnapToGrid(Vector2 p)
        {
            int t = Config.TileSize;
            return new Vector2(Mathf.Round((int)p.x / (float)t) * t, Mathf.Round((int)p.y / (float)t) * t);
        }
    }
}
