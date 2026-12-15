using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The office as the player sees it: the room, one view per sim object,
    /// and the time of day on the lights. Follows the sim; never drives it.
    /// </summary>
    public sealed class OfficeView : MonoBehaviour
    {
        // The window sky blends in this many steps between day and night. Each distinct colour is
        // its own cached material, so blending freely made a new one each game minute: about 300 a look.
        const float SkySteps = 64f;

        Simulation _sim;
        StyleManager _styles;
        readonly Dictionary<OfficeObject, ObjectView> _objects = new Dictionary<OfficeObject, ObjectView>();

        public Room Room { get; private set; }
        public int ObjectViewCount => _objects.Count;
        public ObjectView ViewOf(OfficeObject obj) => _objects.TryGetValue(obj, out var view) ? view : null;
        public IEnumerable<ObjectView> ObjectViews => _objects.Values;
        public float Darkness { get; private set; }

        public static OfficeView Create(Transform parent, Simulation sim, StyleManager styles)
        {
            var go = new GameObject("Office");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<OfficeView>();
            view.Init(sim, styles);
            return view;
        }

        void Init(Simulation sim, StyleManager styles)
        {
            _sim = sim;
            _styles = styles;
            Room = Room.Create(transform, styles, sim.Office);
            foreach (var obj in sim.Office.Objects)
                Add(obj);
            sim.Office.ObjectAdded += Add;
            sim.Office.ObjectRemoved += Remove;
            sim.Office.ObjectMoved += Move;
            ApplyTimeOfDay();
        }

        void OnDestroy()
        {
            if (_sim == null)
                return;
            _sim.Office.ObjectAdded -= Add;
            _sim.Office.ObjectRemoved -= Remove;
            _sim.Office.ObjectMoved -= Move;
        }

        void Update() => ApplyTimeOfDay();

        /// <summary>
        /// The day/night tint goes on the scene lighting; the windows show
        /// the sky; lamps come on as it gets dark; the wall clock keeps time.
        /// </summary>
        public void ApplyTimeOfDay()
        {
            float hour = DayNight.HourOf(_sim.Clock.GameMinutes);
            Darkness = DayNight.Darkness(hour);
            _styles.ApplyLighting(DayNight.Tint(hour), Darkness);

            float skyBlend = Mathf.Round(Darkness * SkySteps) / SkySteps;
            Color sky = Color.Lerp(Palette.SkyDay, Palette.SkyNight, skyBlend);
            foreach (var card in Room.SkyCards)
                card.Set(sky, SurfaceKind.Glow, Mathf.Lerp(1.4f, 0.6f, skyBlend));

            float lampOn = Mathf.InverseLerp(0.15f, 0.45f, Darkness);
            foreach (var lamp in Room.Lamps)
            {
                lamp.Light.intensity = lamp.Brightness * lampOn;
                lamp.Shade.Set(lampOn > 0.5f ? Palette.LampGlow : Palette.LampShade, SurfaceKind.Glow, lampOn > 0.5f ? 2.2f : 0.9f);
            }
            Room.SetClock(_sim.Clock.GameMinutes);
        }

        void Add(OfficeObject obj)
        {
            if (!_objects.ContainsKey(obj))
                _objects[obj] = ObjectView.Create(transform, _styles, Room, obj);
        }

        void Remove(OfficeObject obj)
        {
            if (!_objects.TryGetValue(obj, out var view))
                return;
            _objects.Remove(obj);
            Destroy(view.gameObject);
        }

        void Move(OfficeObject obj)
        {
            if (_objects.TryGetValue(obj, out var view))
                view.Sync();
        }
    }
}
