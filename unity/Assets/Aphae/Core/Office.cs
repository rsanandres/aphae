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
        public float Margin { get; }
        public float Width { get; }
        public float Height { get; }
        /// <summary>True when the furniture is part of the set and cannot be dragged.</summary>
        public bool IsFixedLayout { get; set; }
        /// <summary>Pre-authored blocked cells (Columns x Rows), or null for the draggable office.</summary>
        public bool[] StaticBlockedCells { get; set; }

        public Office() : this(Config.OfficeMargin, Config.DesktopOfficeWidth, Config.DesktopOfficeHeight) { }

        public Office(float margin, float width, float height)
        {
            Margin = margin;
            Width = width;
            Height = height;
        }

        /// <summary>Something that takes up floor but cannot be used: a plant, a floor lamp.</summary>
        public readonly struct Decor
        {
            public readonly string Kind;
            public readonly Vector2 Position;
            public readonly Vector2 Size;

            public Decor(string kind, Vector2 position, Vector2 size)
            {
                Kind = kind;
                Position = position;
                Size = size;
            }

            public Rect Footprint => new Rect(Position - Size * 0.5f, Size);
        }

        readonly List<OfficeObject> _objects = new List<OfficeObject>();
        readonly List<Decor> _decor = new List<Decor>();
        readonly List<SeatNeighbour> _seatNeighbours = new List<SeatNeighbour>();
        public IReadOnlyList<OfficeObject> Objects => _objects;
        public IReadOnlyList<Decor> Decorations => _decor;
        /// <summary>Seats the set data says are next to each other. Empty when the set names none.</summary>
        public IReadOnlyList<SeatNeighbour> SeatNeighbours => _seatNeighbours;

        /// <summary>Two stations that sit side by side, by id.</summary>
        public readonly struct SeatNeighbour
        {
            public readonly string A;
            public readonly string B;

            public SeatNeighbour(string a, string b)
            {
                A = a;
                B = b;
            }
        }

        /// <summary>Remember a neighbouring pair from set data. A pair that names one seat twice is ignored.</summary>
        public void AddSeatNeighbour(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a == b)
                return;
            _seatNeighbours.Add(new SeatNeighbour(a, b));
        }

        public event Action<OfficeObject> ObjectAdded;
        public event Action<OfficeObject> ObjectRemoved;
        public event Action<OfficeObject> ObjectMoved;

        /// <summary>
        /// Set by the sim: where everyone is standing. A placement that would
        /// block the nav cell under any of them is refused, so furniture is
        /// never dropped on top of someone.
        /// </summary>
        public Func<IEnumerable<Vector2>> PeoplePositions;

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
            // Not in the Godot scene: floor-standing decor for the 3D room, kept out of the walkways.
            office.AddDecor("plant", new Vector2(24f, 152f), new Vector2(12f, 12f));
            office.AddDecor("plant", new Vector2(298f, 24f), new Vector2(12f, 12f));
            office.AddDecor("floor_lamp", new Vector2(290f, 142f), new Vector2(8f, 8f));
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

        /// <summary>Register an object that was built already, such as a station from set data.</summary>
        public OfficeObject PlaceExisting(OfficeObject obj)
        {
            if (obj == null)
                return null;
            _objects.Add(obj);
            ObjectAdded?.Invoke(obj);
            return obj;
        }

        /// <summary>Add an object the way the player does: snapped to the tile grid.</summary>
        public OfficeObject AddObject(string type, Vector2 position) => Place(type, SnapToGrid(position));

        public bool Contains(OfficeObject obj) => _objects.Contains(obj);

        public bool RemoveObject(OfficeObject obj)
        {
            if (!_objects.Remove(obj))
                return false;
            ObjectRemoved?.Invoke(obj);
            return true;
        }

        public void AddDecor(string kind, Vector2 position, Vector2 size) => _decor.Add(new Decor(kind, position, size));

        /// <summary>
        /// Move an object to the nearest grid point that keeps it on the
        /// floor. Returns false, changing nothing, if it would overlap
        /// something or cut any object off from the people who use it.
        /// </summary>
        public bool MoveObject(OfficeObject obj, Vector2 position)
        {
            if (IsFixedLayout || obj == null || !obj.IsMovable)
                return false;
            Vector2 snapped = SnapInside(obj, position);
            if (snapped == obj.Position)
                return true;
            if (!IsValidPlacement(obj, snapped))
                return false;
            obj.Position = snapped;
            ObjectMoved?.Invoke(obj);
            return true;
        }

        /// <summary>The grid point nearest a position at which the object's footprint is on the floor.</summary>
        public Vector2 SnapInside(OfficeObject obj, Vector2 position)
        {
            Rect b = Bounds;
            float t = Config.TileSize;
            Vector2 half = (Vector2)obj.Size * 0.5f;
            float minX = Mathf.Ceil((b.xMin + half.x) / t) * t, maxX = Mathf.Floor((b.xMax - half.x) / t) * t;
            float minY = Mathf.Ceil((b.yMin + half.y) / t) * t, maxY = Mathf.Floor((b.yMax - half.y) / t) * t;
            Vector2 snapped = SnapToGrid(position);
            return new Vector2(Mathf.Clamp(snapped.x, minX, maxX), Mathf.Clamp(snapped.y, minY, maxY));
        }

        /// <summary>Every rectangle agents must walk around.</summary>
        public IEnumerable<Rect> Obstacles(OfficeObject moved = null, Vector2 movedTo = default)
        {
            foreach (var obj in _objects)
                if (obj.BlocksNav)
                    yield return obj == moved ? obj.FootprintAt(movedTo) : obj.Footprint;
            foreach (var decor in _decor)
                yield return decor.Footprint;
        }

        /// <summary>
        /// A spot is valid when the object is on the floor, touches nothing
        /// else, blocks the nav cell under nobody, and every object's use
        /// point can still be walked to.
        /// </summary>
        public bool IsValidPlacement(OfficeObject obj, Vector2 position)
        {
            if (IsFixedLayout || obj == null || !obj.IsMovable)
                return false;
            Rect floor = Bounds;
            Rect footprint = obj.FootprintAt(position);
            if (footprint.xMin < floor.xMin || footprint.xMax > floor.xMax || footprint.yMin < floor.yMin || footprint.yMax > floor.yMax)
                return false;
            foreach (var other in _objects)
                if (other != obj && other.Footprint.Overlaps(footprint))
                    return false;
            foreach (var decor in _decor)
                if (decor.Footprint.Overlaps(footprint))
                    return false;
            if (PeoplePositions != null)
            {
                // Judged the way the nav grid will judge it, by the cells the object blocks and not
                // by its outline: someone a hair outside the outline can still be in a blocked cell.
                var under = new NavGrid(floor);
                under.Rebuild(new[] { footprint });
                foreach (Vector2 person in PeoplePositions())
                    if (!under.IsFree(under.CellOf(person)))
                        return false;
            }

            var grid = new NavGrid(floor);
            grid.Rebuild(Obstacles(obj, position));
            HashSet<Vector2Int> region = null;
            foreach (var other in _objects)
            {
                Vector2 usePoint = other == obj ? other.UsePointAt(position) : other.UsePoint;
                if (!grid.IsWalkable(usePoint))
                    return false;
                Vector2Int cell = grid.CellOf(usePoint);
                region ??= grid.Region(cell);
                if (!region.Contains(cell))
                    return false;
            }
            return true;
        }

        /// <summary>A number for how the fixed part of the floor is laid out. It is another one once a set has been rearranged.</summary>
        internal int LayoutMark
        {
            get
            {
                unchecked
                {
                    uint mark = 2166136261;
                    void Add(int value) => mark = (mark ^ (uint)value) * 16777619;
                    void AddPoint(Vector2 point)
                    {
                        Add(BitConverter.SingleToInt32Bits(point.x));
                        Add(BitConverter.SingleToInt32Bits(point.y));
                    }
                    // The invitation-only harmony mic shares the piano approach and
                    // adds no obstacle. An older Velvet save can keep everyone seated.
                    foreach (var obj in _objects)
                        if (!obj.IsMovable && obj.Type != "harmony")
                        {
                            foreach (char c in obj.Id ?? "")
                                Add(c);
                            AddPoint(obj.Position);
                            AddPoint(obj.UsePoint);
                            if (obj.Way != null)
                            {
                                AddPoint(obj.Way.Floor);
                                AddPoint(obj.Way.PointAt(obj.Way.Length));
                                Add(BitConverter.SingleToInt32Bits(obj.Way.Length));
                            }
                        }
                    foreach (var decor in _decor)
                    {
                        AddPoint(decor.Position);
                        AddPoint(decor.Size);
                    }
                    AddPoint(new Vector2(Width, Height));
                    if (StaticBlockedCells != null)
                        foreach (bool blocked in StaticBlockedCells)
                            Add(blocked ? 1 : 0);
                    return (int)mark;
                }
            }
        }

        public Vector2 ClampInside(Vector2 p)
        {
            Rect b = Bounds;
            return new Vector2(Mathf.Clamp(p.x, b.xMin, b.xMax), Mathf.Clamp(p.y, b.yMin, b.yMax));
        }

        public static Vector2 SnapToGrid(Vector2 p)
        {
            // Half a tile rounds up, as Godot's snappedi does (Mathf.Round would send halves to the even tile).
            int t = Config.TileSize;
            return new Vector2(Mathf.Floor((int)p.x / (float)t + 0.5f) * t, Mathf.Floor((int)p.y / (float)t + 0.5f) * t);
        }
    }
}
