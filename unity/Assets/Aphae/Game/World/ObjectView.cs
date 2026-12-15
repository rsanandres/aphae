using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// One piece of furniture agents can use, built from styled primitives
    /// around the sim object's position: a desk with its chair, monitor and
    /// lamp, the couch, or the coffee station. Shows when it is in use.
    /// </summary>
    public sealed class ObjectView : MonoBehaviour
    {
        StyledRenderer _screen;
        Transform _cup;
        bool _inUse;

        public OfficeObject Model { get; private set; }
        /// <summary>Where an agent using the object is placed (chair seat, couch seat, standing spot).</summary>
        public Transform UseAnchor { get; private set; }
        public bool InUse => _inUse;

        public static ObjectView Create(Transform parent, StyleManager styles, Room room, OfficeObject model)
        {
            var go = new GameObject(model.DisplayName);
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<ObjectView>();
            view.Model = model;
            switch (model.Type)
            {
                case "desk": view.BuildDesk(styles, room); break;
                case "couch": view.BuildCouch(styles); break;
                case "coffee_machine": view.BuildCoffee(styles); break;
                default: // no model yet, as for the confession booth: just where its user stands, facing out into the room
                    view.UseAnchor = Build.Group("Use Anchor", go.transform, new Vector3(0f, 0f, -WorldSpace.Units(Config.ObjectApproach)));
                    view.UseAnchor.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    break;
            }

            // The collider comes from the sim footprint, so picking is the same in every look.
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(WorldSpace.Units(model.Size.x), 1.2f, WorldSpace.Units(model.Size.y));
            box.center = new Vector3(0f, 0.6f, 0f);
            view.Sync();
            return view;
        }

        /// <summary>Follow the sim object's position.</summary>
        public void Sync() => transform.position = WorldSpace.ToUnity(Model.Position);

        public void SetInUse(bool inUse)
        {
            if (_inUse == inUse)
                return;
            _inUse = inUse;
            if (_screen != null)
            {
                if (inUse)
                    _screen.Set(Palette.ScreenOn, SurfaceKind.Glow, 1.5f);
                else
                    _screen.Set(Palette.ScreenOff, SurfaceKind.Opaque);
            }
            if (_cup != null)
                _cup.gameObject.SetActive(!inUse); // the cup is in someone's hand
        }

        void BuildDesk(StyleManager s, Room room)
        {
            var t = transform;
            Build.Box(s, t, "Top", new Vector3(1.5f, 0.07f, 0.85f), new Vector3(0f, 0.735f, 0f), Palette.WoodMid);
            Build.Box(s, t, "Edge", new Vector3(1.52f, 0.03f, 0.87f), new Vector3(0f, 0.785f, 0f), Palette.WoodLight);
            foreach (float x in new[] { -0.68f, 0.68f })
                foreach (float z in new[] { -0.36f, 0.36f })
                    Build.Box(s, t, "Leg", new Vector3(0.08f, 0.7f, 0.08f), new Vector3(x, 0.35f, z), Palette.WoodDark);

            // Monitor on the far edge, facing the chair.
            Build.Box(s, t, "Monitor Foot", new Vector3(0.24f, 0.02f, 0.16f), new Vector3(0f, 0.81f, 0.24f), Palette.MidGray);
            Build.Box(s, t, "Monitor Neck", new Vector3(0.05f, 0.14f, 0.04f), new Vector3(0f, 0.88f, 0.27f), Palette.MidGray);
            Build.Box(s, t, "Monitor", new Vector3(0.64f, 0.4f, 0.05f), new Vector3(0f, 1.14f, 0.27f), Palette.DarkGray);
            _screen = Build.Box(s, t, "Screen", new Vector3(0.56f, 0.32f, 0.012f), new Vector3(0f, 1.14f, 0.241f), Palette.ScreenOff, shadows: false);
            Build.Box(s, t, "Keyboard", new Vector3(0.38f, 0.02f, 0.13f), new Vector3(0f, 0.81f, -0.14f), Palette.LightGray, shadows: false);

            // Desk lamp, lit in the evening.
            var lamp = Build.Group("Desk Lamp", t, new Vector3(0.58f, 0.8f, 0.24f));
            Build.Cylinder(s, lamp, "Base", 0.07f, 0.02f, new Vector3(0f, 0.01f, 0f), Palette.DarkGray);
            Build.Cylinder(s, lamp, "Arm", 0.015f, 0.3f, new Vector3(0f, 0.16f, 0f), Palette.MidGray);
            var shade = Build.Cylinder(s, lamp, "Shade", 0.11f, 0.1f, new Vector3(0f, 0.34f, 0f), Palette.LampShade,
                topRadius: 0.05f, kind: SurfaceKind.Glow, glow: 1f);
            room.RegisterLamp(Room.AddLampLight(lamp, new Vector3(0f, 0.3f, -0.1f), 3.5f), shade, 2.2f);

            // Chair on the near side; the agent sits here.
            float approach = WorldSpace.Units(Config.ObjectApproach);
            var chair = Build.Group("Chair", t, new Vector3(0f, 0f, -approach));
            Build.Cylinder(s, chair, "Base", 0.24f, 0.04f, new Vector3(0f, 0.02f, 0f), Palette.DarkGray);
            Build.Cylinder(s, chair, "Post", 0.035f, 0.4f, new Vector3(0f, 0.22f, 0f), Palette.DarkGray);
            Build.Box(s, chair, "Seat", new Vector3(0.46f, 0.07f, 0.46f), new Vector3(0f, 0.45f, 0f), Palette.Cushion);
            Build.Box(s, chair, "Back", new Vector3(0.46f, 0.5f, 0.07f), new Vector3(0f, 0.74f, -0.2f), Palette.CushionDark);
            UseAnchor = Build.Group("Use Anchor", t, new Vector3(0f, 0.485f, -approach));
        }

        void BuildCouch(StyleManager s)
        {
            var t = transform;
            foreach (float x in new[] { -0.9f, 0.9f })
                foreach (float z in new[] { -0.36f, 0.36f })
                    Build.Box(s, t, "Foot", new Vector3(0.08f, 0.1f, 0.08f), new Vector3(x, 0.05f, z), Palette.Outline);
            Build.Box(s, t, "Base", new Vector3(2f, 0.3f, 0.9f), new Vector3(0f, 0.25f, 0f), Palette.Cushion);
            Build.Box(s, t, "Back", new Vector3(2f, 0.55f, 0.24f), new Vector3(0f, 0.62f, 0.33f), Palette.CushionDark);
            foreach (float x in new[] { -0.89f, 0.89f })
                Build.Box(s, t, "Arm", new Vector3(0.22f, 0.42f, 0.9f), new Vector3(x, 0.5f, 0f), Palette.CushionDark);
            foreach (float x in new[] { -0.39f, 0.39f })
                Build.Box(s, t, "Cushion", new Vector3(0.74f, 0.12f, 0.6f), new Vector3(x, 0.46f, -0.1f), Palette.CushionLight);
            UseAnchor = Build.Group("Use Anchor", t, new Vector3(0f, 0.52f, -0.05f));
            UseAnchor.localRotation = Quaternion.Euler(0f, 180f, 0f); // sit facing out into the room
        }

        void BuildCoffee(StyleManager s)
        {
            var t = transform;
            Build.Box(s, t, "Counter", new Vector3(0.9f, 0.78f, 0.7f), new Vector3(0f, 0.39f, 0f), Palette.WoodMid);
            Build.Box(s, t, "Counter Top", new Vector3(0.96f, 0.05f, 0.76f), new Vector3(0f, 0.805f, 0f), Palette.WoodLight);
            Build.Box(s, t, "Machine", new Vector3(0.46f, 0.5f, 0.36f), new Vector3(0f, 1.08f, 0.08f), Palette.MidGray);
            Build.Box(s, t, "Band", new Vector3(0.47f, 0.08f, 0.37f), new Vector3(0f, 1.27f, 0.08f), Palette.Red);
            Build.Box(s, t, "Top", new Vector3(0.48f, 0.04f, 0.38f), new Vector3(0f, 1.35f, 0.08f), Palette.DarkGray);
            Build.Box(s, t, "Tray", new Vector3(0.3f, 0.03f, 0.16f), new Vector3(0f, 0.845f, -0.2f), Palette.DarkGray, shadows: false);
            Build.Box(s, t, "Light", new Vector3(0.04f, 0.04f, 0.012f), new Vector3(0.15f, 1.12f, -0.105f), Palette.Green, SurfaceKind.Glow, 1.6f);
            _cup = Build.Cylinder(s, t, "Cup", 0.05f, 0.09f, new Vector3(0f, 0.905f, -0.2f), Palette.Cream, topRadius: 0.06f).transform;
            UseAnchor = Build.Group("Use Anchor", t, new Vector3(0f, 0f, -WorldSpace.Units(Config.ObjectApproach)));
        }
    }
}
