using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The room shell and its view-only decor, built from styled primitives:
    /// checkered floor on a plinth, four walls with baseboards and caps,
    /// windows in the back wall, a wall clock, pictures, a rug, plants and a
    /// floor lamp. Each wall can drop to a low stub so the camera always
    /// sees inside.
    /// </summary>
    public sealed class Room : MonoBehaviour
    {
        public const float WallHeight = 3f;
        public const float WallThickness = 0.3f;
        public const float StubHeight = 0.35f;
        const float LowerSpeed = 6f;

        public sealed class Wall
        {
            public string Name;
            public Transform Root;
            public Transform Upper;
            /// <summary>Points out of the room.</summary>
            public Vector3 Outward;
            public bool Lowered;
            public float Raise = 1f; // 1 standing, 0 down to the stub
        }

        public sealed class Lamp
        {
            public Light Light;
            public StyledRenderer Shade;
            public float Brightness;
        }

        readonly List<Wall> _walls = new List<Wall>();
        readonly List<StyledRenderer> _skyCards = new List<StyledRenderer>();
        readonly List<Lamp> _lamps = new List<Lamp>();
        Transform _hourHand, _minuteHand;

        public IReadOnlyList<Wall> Walls => _walls;
        public IReadOnlyList<StyledRenderer> SkyCards => _skyCards;
        public IReadOnlyList<Lamp> Lamps => _lamps;
        public float Width { get; private set; }
        public float Depth { get; private set; }

        public static Room Create(Transform parent, StyleManager styles, Office office)
        {
            var go = new GameObject("Room");
            go.transform.SetParent(parent, false);
            var room = go.AddComponent<Room>();
            room.BuildAll(styles, office);
            return room;
        }

        public void SetWallLowered(int index, bool lowered) => _walls[index].Lowered = lowered;

        public void RegisterLamp(Light light, StyledRenderer shade, float brightness)
        {
            _lamps.Add(new Lamp { Light = light, Shade = shade, Brightness = brightness });
        }

        /// <summary>Point the wall clock's hands at a game time.</summary>
        public void SetClock(float gameMinutes)
        {
            if (_hourHand == null)
                return;
            float hours = gameMinutes / 60f;
            // Seen from inside the room, clockwise is a negative turn about the wall's normal.
            _hourHand.localRotation = Quaternion.Euler(0f, 0f, -(hours % 12f) / 12f * 360f);
            _minuteHand.localRotation = Quaternion.Euler(0f, 0f, -(gameMinutes % 60f) / 60f * 360f);
        }

        void Update()
        {
            foreach (var wall in _walls)
            {
                float target = wall.Lowered ? 0f : 1f;
                if (Mathf.Approximately(wall.Raise, target))
                    continue;
                wall.Raise = Mathf.MoveTowards(wall.Raise, target, LowerSpeed * Time.unscaledDeltaTime);
                ApplyRaise(wall);
            }
        }

        static void ApplyRaise(Wall wall)
        {
            bool visible = wall.Raise > 0.01f;
            if (wall.Upper.gameObject.activeSelf != visible)
                wall.Upper.gameObject.SetActive(visible);
            float eased = wall.Raise * wall.Raise * (3f - 2f * wall.Raise);
            wall.Upper.localScale = new Vector3(1f, Mathf.Max(eased, 0.01f), 1f);
        }

        /// <summary>Drop or raise a wall at once, with no easing.</summary>
        public void SnapWall(int index, bool lowered)
        {
            var wall = _walls[index];
            wall.Lowered = lowered;
            wall.Raise = lowered ? 0f : 1f;
            ApplyRaise(wall);
        }

        // --- Construction ---

        void BuildAll(StyleManager styles, Office office)
        {
            Width = WorldSpace.Units(office.Width);
            Depth = WorldSpace.Units(office.Height);
            Vector3 centre = WorldSpace.ToUnity(office.Bounds.center);
            transform.position = centre;

            BuildFloor(styles, office);
            float t = WallThickness;
            var north = BuildWall(styles, "Wall North", new Vector3(0f, 0f, Depth * 0.5f + t * 0.5f), 0f, Width + t * 2f, true);
            BuildWall(styles, "Wall South", new Vector3(0f, 0f, -Depth * 0.5f - t * 0.5f), 180f, Width + t * 2f, false);
            var east = BuildWall(styles, "Wall East", new Vector3(Width * 0.5f + t * 0.5f, 0f, 0f), 90f, Depth, false);
            var west = BuildWall(styles, "Wall West", new Vector3(-Width * 0.5f - t * 0.5f, 0f, 0f), -90f, Depth, false);

            BuildClock(styles, north.Upper, new Vector3(-2.75f, 2.05f - StubHeight, -t * 0.5f));
            BuildPicture(styles, east.Upper, new Vector3(-1.4f, 1.85f - StubHeight, -t * 0.5f), Palette.Orange, Palette.WarmYellow);
            BuildPicture(styles, west.Upper, new Vector3(1.2f, 1.85f - StubHeight, -t * 0.5f), Palette.Teal, Palette.Cream);

            BuildRug(styles, WorldSpace.ToUnity(new Vector2(248f, 150f)) - centre);
            int plants = 0;
            foreach (var decor in office.Decorations)
            {
                Vector3 at = WorldSpace.ToUnity(decor.Position) - centre;
                if (decor.Kind == "plant")
                    BuildPlant(styles, at, plants++ % 2 == 0 ? 1f : 0.85f);
                else if (decor.Kind == "floor_lamp")
                    BuildFloorLamp(styles, at);
            }
        }

        void BuildFloor(StyleManager styles, Office office)
        {
            var floor = Build.Group("Floor", transform, Vector3.zero);
            Build.Box(styles, floor, "Plinth", new Vector3(Width + 1.1f, 0.3f, Depth + 1.1f), new Vector3(0f, -0.27f, 0f), Palette.Plinth);

            // The Godot floor's 32px checker, one tile per cell.
            const float cell = 32f, gap = 0f, thickness = 0.12f;
            Vector3 origin = WorldSpace.ToUnity(office.Bounds.center);
            int columns = Mathf.CeilToInt(office.Width / cell), rows = Mathf.CeilToInt(office.Height / cell);
            for (int ty = 0; ty < rows; ty++)
            {
                for (int tx = 0; tx < columns; tx++)
                {
                    float w = Mathf.Min(cell, office.Width - tx * cell), h = Mathf.Min(cell, office.Height - ty * cell);
                    if (w <= 0f || h <= 0f)
                        continue;
                    var simCentre = new Vector2(office.Margin + tx * cell + w * 0.5f, office.Margin + ty * cell + h * 0.5f);
                    Vector3 at = WorldSpace.ToUnity(simCentre, -thickness * 0.5f) - origin;
                    Color color = (tx + ty) % 2 == 1 ? Palette.FloorAlt : Palette.FloorBase;
                    Build.Box(styles, floor, $"Tile {tx},{ty}",
                        new Vector3(WorldSpace.Units(w) - gap, thickness, WorldSpace.Units(h) - gap), at, color, shadows: false, flat: true);
                }
            }
        }

        /// <summary>
        /// A wall built along its local X axis with its outside toward local +Z.
        /// Everything above the stub hangs off Upper, which scales down to hide it.
        /// </summary>
        Wall BuildWall(StyleManager styles, string wallName, Vector3 at, float yaw, float length, bool windows)
        {
            var root = Build.Group(wallName, transform, at);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float t = WallThickness;

            Build.Box(styles, root, "Stub", new Vector3(length, StubHeight, t), new Vector3(0f, StubHeight * 0.5f, 0f), Palette.Wall, shadows: false, flat: true);
            Build.Box(styles, root, "Baseboard", new Vector3(length - t * 2f, 0.2f, 0.06f), new Vector3(0f, 0.1f, -t * 0.5f - 0.03f), Palette.Baseboard, shadows: false);

            var upper = Build.Group("Upper", root, new Vector3(0f, StubHeight, 0f));
            float upperHeight = WallHeight - StubHeight;
            if (!windows)
            {
                Build.Box(styles, upper, "Face", new Vector3(length, upperHeight, t), new Vector3(0f, upperHeight * 0.5f, 0f), Palette.Wall, shadows: false, flat: true);
            }
            else
            {
                // Three windows: a band below the sills, a band above the heads, piers between.
                const float sill = 1.1f, head = 2.4f, windowWidth = 2.6f;
                float[] centres = { -5.6f, 0f, 5.6f };
                Build.Box(styles, upper, "Below", new Vector3(length, sill - StubHeight, t), new Vector3(0f, (sill - StubHeight) * 0.5f, 0f), Palette.Wall, shadows: false, flat: true);
                Build.Box(styles, upper, "Above", new Vector3(length, WallHeight - head, t), new Vector3(0f, head - StubHeight + (WallHeight - head) * 0.5f, 0f), Palette.Wall, shadows: false, flat: true);
                float left = -length * 0.5f;
                for (int i = 0; i <= centres.Length; i++)
                {
                    float right = i < centres.Length ? centres[i] - windowWidth * 0.5f : length * 0.5f;
                    Build.Box(styles, upper, "Pier " + i, new Vector3(right - left, head - sill, t),
                        new Vector3((left + right) * 0.5f, (sill + head) * 0.5f - StubHeight, 0f), Palette.Wall, shadows: false, flat: true);
                    if (i < centres.Length)
                    {
                        BuildWindow(styles, upper, new Vector3(centres[i], (sill + head) * 0.5f - StubHeight, 0f), windowWidth, head - sill);
                        left = centres[i] + windowWidth * 0.5f;
                    }
                }
            }
            Build.Box(styles, upper, "Cap", new Vector3(length + 0.08f, 0.1f, t + 0.1f), new Vector3(0f, upperHeight + 0.05f, 0f), Palette.WallCap, shadows: false);

            var wall = new Wall { Name = wallName, Root = root, Upper = upper, Outward = root.forward };
            _walls.Add(wall);
            return wall;
        }

        void BuildWindow(StyleManager styles, Transform parent, Vector3 at, float width, float height)
        {
            var window = Build.Group("Window", parent, at);
            float t = WallThickness + 0.08f, bar = 0.08f;
            Build.Box(styles, window, "Frame Top", new Vector3(width, bar, t), new Vector3(0f, height * 0.5f - bar * 0.5f, 0f), Palette.WindowFrame, shadows: false);
            Build.Box(styles, window, "Frame Bottom", new Vector3(width + 0.12f, bar, t + 0.12f), new Vector3(0f, -height * 0.5f + bar * 0.5f, 0f), Palette.WindowFrame, shadows: false);
            Build.Box(styles, window, "Frame Left", new Vector3(bar, height, t), new Vector3(-width * 0.5f + bar * 0.5f, 0f, 0f), Palette.WindowFrame, shadows: false);
            Build.Box(styles, window, "Frame Right", new Vector3(bar, height, t), new Vector3(width * 0.5f - bar * 0.5f, 0f, 0f), Palette.WindowFrame, shadows: false);
            Build.Box(styles, window, "Mullion", new Vector3(bar * 0.7f, height, t * 0.6f), Vector3.zero, Palette.WindowFrame, shadows: false);
            _skyCards.Add(Build.Box(styles, window, "Sky", new Vector3(width - bar, height - bar, 0.04f), new Vector3(0f, 0f, WallThickness * 0.5f - 0.02f), Palette.SkyDay, SurfaceKind.Glow, 1.4f));
            Build.Box(styles, window, "Glass", new Vector3(width - bar, height - bar, 0.03f), new Vector3(0f, 0f, -0.05f), Palette.Glass, SurfaceKind.Transparent);
        }

        void BuildClock(StyleManager styles, Transform wallUpper, Vector3 at)
        {
            var clock = Build.Group("Clock", wallUpper, at);
            clock.localRotation = Quaternion.Euler(90f, 0f, 0f); // lay the discs flat against the wall
            Build.Cylinder(styles, clock, "Rim", 0.4f, 0.05f, new Vector3(0f, -0.025f, 0f), Palette.DarkGray, shadows: false);
            Build.Cylinder(styles, clock, "Face", 0.34f, 0.03f, new Vector3(0f, -0.06f, 0f), Palette.ClockFace, shadows: false);

            // Hands turn in the wall's plane, so they hang off an unrotated pivot.
            var hands = Build.Group("Hands", wallUpper, at + new Vector3(0f, 0f, -0.085f));
            _hourHand = Build.Group("Hour", hands, Vector3.zero);
            Build.Box(styles, _hourHand, "Hand", new Vector3(0.05f, 0.18f, 0.02f), new Vector3(0f, 0.08f, 0f), Palette.Outline, shadows: false);
            _minuteHand = Build.Group("Minute", hands, new Vector3(0f, 0f, -0.012f));
            Build.Box(styles, _minuteHand, "Hand", new Vector3(0.035f, 0.27f, 0.02f), new Vector3(0f, 0.12f, 0f), Palette.Red, shadows: false);
        }

        static void BuildPicture(StyleManager styles, Transform wallUpper, Vector3 at, Color ground, Color figure)
        {
            var picture = Build.Group("Picture", wallUpper, at);
            Build.Box(styles, picture, "Frame", new Vector3(1.3f, 0.95f, 0.07f), new Vector3(0f, 0f, -0.035f), Palette.WoodDark, shadows: false);
            Build.Box(styles, picture, "Canvas", new Vector3(1.1f, 0.75f, 0.03f), new Vector3(0f, 0f, -0.075f), ground, shadows: false);
            Build.Box(styles, picture, "Figure", new Vector3(0.42f, 0.3f, 0.02f), new Vector3(-0.15f, -0.08f, -0.095f), figure, shadows: false);
        }

        void BuildRug(StyleManager styles, Vector3 at)
        {
            var rug = Build.Group("Rug", transform, at);
            Build.Box(styles, rug, "Border", new Vector3(3.5f, 0.02f, 1.5f), new Vector3(0f, 0.01f, 0f), Palette.RugBorder, shadows: false);
            Build.Box(styles, rug, "Field", new Vector3(3.2f, 0.03f, 1.2f), new Vector3(0f, 0.015f, 0f), Palette.Rug, shadows: false);
        }

        void BuildPlant(StyleManager styles, Vector3 at, float scale)
        {
            var plant = Build.Group("Plant", transform, at);
            plant.localScale = Vector3.one * scale;
            Build.Cylinder(styles, plant, "Pot", 0.2f, 0.34f, new Vector3(0f, 0.17f, 0f), Palette.Pot, topRadius: 0.27f);
            Build.Cylinder(styles, plant, "Stem", 0.035f, 0.5f, new Vector3(0f, 0.55f, 0f), Palette.LeafDark);
            Build.Sphere(styles, plant, "Leaves", new Vector3(0.34f, 0.3f, 0.34f), new Vector3(0f, 0.92f, 0f), Palette.Leaf);
            Build.Sphere(styles, plant, "Leaves", new Vector3(0.24f, 0.22f, 0.24f), new Vector3(0.2f, 0.7f, 0.08f), Palette.LeafDark);
            Build.Sphere(styles, plant, "Leaves", new Vector3(0.22f, 0.2f, 0.22f), new Vector3(-0.18f, 0.72f, -0.1f), Palette.Leaf);
        }

        void BuildFloorLamp(StyleManager styles, Vector3 at)
        {
            var lamp = Build.Group("Floor Lamp", transform, at);
            Build.Cylinder(styles, lamp, "Base", 0.2f, 0.05f, new Vector3(0f, 0.025f, 0f), Palette.DarkGray);
            Build.Cylinder(styles, lamp, "Pole", 0.03f, 1.5f, new Vector3(0f, 0.8f, 0f), Palette.MidGray);
            var shade = Build.Cylinder(styles, lamp, "Shade", 0.3f, 0.34f, new Vector3(0f, 1.6f, 0f), Palette.LampShade,
                topRadius: 0.18f, kind: SurfaceKind.Glow, glow: 1f);
            RegisterLamp(AddLampLight(lamp, new Vector3(0f, 1.45f, 0f), 6f), shade, 3.2f);
        }

        public static Light AddLampLight(Transform parent, Vector3 at, float range)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Palette.LampGlow;
            light.range = range;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return light;
        }
    }
}
