using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Aphae.Game
{
    /// <summary>
    /// Draws the office: the room, one sprite per object with a ground
    /// shadow, and the day/night tint, which rides on the global 2D light
    /// so it colours the world and leaves the UI alone.
    /// </summary>
    public sealed class OfficeView : MonoBehaviour
    {
        public const int RoomSortingOrder = -1000;
        const float ObjectShadowAlpha = 0.18f;

        Simulation _sim;
        Light2D _globalLight;
        SpriteRenderer _room;
        readonly Dictionary<OfficeObject, SpriteRenderer> _objects = new Dictionary<OfficeObject, SpriteRenderer>();

        public Color CurrentTint => _globalLight != null ? _globalLight.color : Color.white;
        public int ObjectViewCount => _objects.Count;
        public SpriteRenderer ViewOf(OfficeObject obj) => _objects.TryGetValue(obj, out var r) ? r : null;

        public static OfficeView Create(Transform parent, Simulation sim, Light2D globalLight)
        {
            var go = new GameObject("Office");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<OfficeView>();
            view.Build(sim, globalLight);
            return view;
        }

        void Build(Simulation sim, Light2D globalLight)
        {
            _sim = sim;
            _globalLight = globalLight;

            _room = MakeSprite("Room", transform, SpriteFactory.DrawRoom(sim.Office).ToSprite("Room"));
            _room.transform.position = Vector3.zero; // the room canvas is the whole view
            _room.sortingOrder = RoomSortingOrder;

            foreach (var obj in sim.Office.Objects)
                AddObject(obj);
            sim.Office.ObjectAdded += AddObject;
            sim.Office.ObjectRemoved += RemoveObject;
            sim.Office.ObjectMoved += PlaceObject;
            ApplyTint();
        }

        void OnDestroy()
        {
            if (_sim == null)
                return;
            _sim.Office.ObjectAdded -= AddObject;
            _sim.Office.ObjectRemoved -= RemoveObject;
            _sim.Office.ObjectMoved -= PlaceObject;
        }

        void Update() => ApplyTint();

        void ApplyTint()
        {
            if (_globalLight != null)
                _globalLight.color = DayNight.Tint(DayNight.HourOf(_sim.Clock.GameMinutes));
        }

        void AddObject(OfficeObject obj)
        {
            var canvas = SpriteFactory.DrawObject(obj.Type);
            if (canvas == null)
                return;
            var renderer = MakeSprite(obj.DisplayName, transform, canvas.ToSprite(obj.Type));
            _objects[obj] = renderer;

            // A squashed ellipse under the object, as the Godot build draws it.
            float halfW = canvas.Width * 0.5f, halfH = canvas.Height * 0.5f;
            var shadow = MakeSprite("Shadow", renderer.transform,
                SpriteFactory.DrawShadow(halfW * 0.9f, 0.3f).ToSprite("Shadow"));
            shadow.color = new Color(1f, 1f, 1f, ObjectShadowAlpha);
            shadow.transform.localPosition = new Vector3(0f, -(halfH - 1f) / WorldSpace.PixelsPerUnit, 0f);
            PlaceObject(obj);
        }

        void PlaceObject(OfficeObject obj)
        {
            if (!_objects.TryGetValue(obj, out var renderer))
                return;
            renderer.transform.position = WorldSpace.ToUnity(obj.Position);
            renderer.sortingOrder = WorldSpace.SortingOrder(obj.Position.y);
            var shadow = renderer.transform.GetChild(0).GetComponent<SpriteRenderer>();
            shadow.sortingOrder = RoomSortingOrder + 1; // on the floor, under everything standing on it
        }

        void RemoveObject(OfficeObject obj)
        {
            if (!_objects.TryGetValue(obj, out var renderer))
                return;
            _objects.Remove(obj);
            Destroy(renderer.gameObject);
        }

        public static SpriteRenderer MakeSprite(string name, Transform parent, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            return renderer;
        }
    }
}
