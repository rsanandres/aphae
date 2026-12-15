using System;
using Aphae.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aphae.Game
{
    /// <summary>
    /// The player's hand in the office: press on a piece of furniture and
    /// drag it across the floor. A ghost snapped to the tile grid shows
    /// where it would land, green where that is allowed and red where it
    /// is not; releasing on green moves it and the agents re-route.
    /// </summary>
    public sealed class FurnitureDrag : MonoBehaviour
    {
        const float DragThresholdPixels = 6f;
        // Checking a spot rebuilds a nav grid and flood-fills it: too much to do every frame of a
        // drag. The same tile is only looked at again this often (people walk on and off it).
        const float RecheckSeconds = 0.2f;

        Simulation _sim;
        OfficeView _office;
        StyleManager _styles;
        Camera _camera;
        AgentSelection _selection;

        ObjectView _pressed;
        Vector2 _pressPoint;
        Transform _ghost;
        StyledRenderer _ghostSlab, _ghostBody, _ghostSpot;
        bool _hasCandidate;
        float _recheckAt;

        public bool InputEnabled = true;
        public bool IsDragging { get; private set; }
        public ObjectView Dragged => IsDragging ? _pressed : null;
        public Vector2 Candidate { get; private set; }
        public bool CandidateValid { get; private set; }

        /// <summary>Raised when a drag ends: the object and whether it moved.</summary>
        public event Action<ObjectView, bool> Dropped;
        /// <summary>Raised when the player tries to pick up something that is in use.</summary>
        public event Action<ObjectView> Refused;

        public static FurnitureDrag Create(Transform parent, Simulation sim, OfficeView office, StyleManager styles,
            Camera camera, AgentSelection selection)
        {
            var go = new GameObject("Furniture Drag");
            go.transform.SetParent(parent, false);
            var drag = go.AddComponent<FurnitureDrag>();
            drag._sim = sim;
            drag._office = office;
            drag._styles = styles;
            drag._camera = camera;
            drag._selection = selection;
            drag.BuildGhost();
            return drag;
        }

        void BuildGhost()
        {
            _ghost = Build.Group("Ghost", transform, Vector3.zero);
            _ghostSlab = Build.Box(_styles, _ghost, "Footprint", Vector3.one, Vector3.zero, Palette.GhostValid, SurfaceKind.Transparent, shadows: false, flat: true);
            _ghostBody = Build.Box(_styles, _ghost, "Body", Vector3.one, Vector3.zero, Palette.GhostValid, SurfaceKind.Transparent, shadows: false, flat: true);
            _ghostSpot = Build.Cylinder(_styles, _ghost, "Use Spot", 0.28f, 0.02f, Vector3.zero, Palette.GhostValid, kind: SurfaceKind.Transparent, shadows: false);
            _ghost.gameObject.SetActive(false);
        }

        /// <summary>Where an object would land if dropped at a floor point, and whether it may.</summary>
        public static Vector2 Resolve(Office office, OfficeObject obj, Vector2 simPoint, out bool valid)
        {
            Vector2 snapped = office.SnapInside(obj, simPoint);
            valid = snapped == obj.Position || office.IsValidPlacement(obj, snapped);
            return snapped;
        }

        /// <summary>The furniture under a screen point, or null.</summary>
        public ObjectView Pick(Vector2 screenPoint)
        {
            Ray ray = _camera.ScreenPointToRay(screenPoint);
            return Physics.Raycast(ray, out var hit, 500f) ? hit.collider.GetComponentInParent<ObjectView>() : null;
        }

        /// <summary>The floor point under a screen point, in sim pixels.</summary>
        public bool FloorPoint(Vector2 screenPoint, out Vector2 simPoint)
        {
            Ray ray = _camera.ScreenPointToRay(screenPoint);
            simPoint = default;
            if (Mathf.Abs(ray.direction.y) < 1e-5f)
                return false;
            float distance = -ray.origin.y / ray.direction.y;
            if (distance <= 0f)
                return false;
            simPoint = WorldSpace.ToSim(ray.origin + ray.direction * distance);
            return true;
        }

        // The three steps of a drag, callable directly so a drag can be driven without a mouse.

        public bool Begin(ObjectView view)
        {
            if (view == null)
                return false;
            if (view.Model.OccupantCount > 0)
            {
                Refused?.Invoke(view);
                return false;
            }
            _pressed = view;
            IsDragging = true;
            if (_selection != null)
                _selection.InputEnabled = false;

            Vector3 size = new Vector3(WorldSpace.Units(view.Model.Size.x), 1f, WorldSpace.Units(view.Model.Size.y));
            _ghostSlab.transform.localScale = new Vector3(size.x + 0.1f, 0.04f, size.z + 0.1f);
            _ghostSlab.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            _ghostBody.transform.localScale = new Vector3(size.x, 0.9f, size.z);
            _ghostBody.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            _ghostSpot.transform.localPosition = new Vector3(0f, 0.03f, -WorldSpace.Units(Config.ObjectApproach));
            _ghost.gameObject.SetActive(true);
            _hasCandidate = false;
            MoveTo(view.Model.Position);
            return true;
        }

        public void MoveTo(Vector2 simPoint)
        {
            if (!IsDragging)
                return;
            Vector2 snapped = _sim.Office.SnapInside(_pressed.Model, simPoint);
            if (_hasCandidate && snapped == Candidate && Time.unscaledTime < _recheckAt)
                return; // still over the tile just checked; the drop itself asks again
            Candidate = Resolve(_sim.Office, _pressed.Model, simPoint, out bool valid);
            CandidateValid = valid;
            _hasCandidate = true;
            _recheckAt = Time.unscaledTime + RecheckSeconds;
            _ghost.position = WorldSpace.ToUnity(Candidate);
            Color color = valid ? Palette.GhostValid : Palette.GhostInvalid;
            _ghostSlab.SetColor(color);
            _ghostBody.SetColor(color);
            _ghostSpot.SetColor(color);
        }

        public bool End() => Finish(drop: true);

        /// <summary>Abandon a drag without moving anything (a menu opened mid-drag).</summary>
        public void Cancel() => Finish(drop: false);

        bool Finish(bool drop)
        {
            if (!IsDragging)
                return false;
            var view = _pressed;
            // The ghost's verdict can be a fifth of a second old either way, so a drop does not go by
            // it: MoveObject checks the spot as it is now, and moves the object only if it is free.
            bool moved = drop && Candidate != view.Model.Position && _sim.Office.MoveObject(view.Model, Candidate);
            if (!drop)
                CandidateValid = false;
            IsDragging = false;
            _pressed = null;
            _ghost.gameObject.SetActive(false);
            if (_selection != null)
                _selection.InputEnabled = true;
            Dropped?.Invoke(view, moved);
            return moved;
        }

        void Update()
        {
            var mouse = Mouse.current;
            if (!InputEnabled || mouse == null)
                return; // a drag driven from code (or a test) is left alone
            Vector2 pointer = mouse.position.ReadValue();

            if (IsDragging)
            {
                if (FloorPoint(pointer, out Vector2 simPoint))
                    MoveTo(simPoint);
                if (!mouse.leftButton.isPressed)
                    End();
                return;
            }

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (mouse.leftButton.wasPressedThisFrame && !overUi)
            {
                // An agent in front of furniture wins the click.
                var agent = _selection != null ? _selection.Pick(pointer) : null;
                _pressed = agent == null ? Pick(pointer) : null;
                _pressPoint = pointer;
            }
            else if (_pressed != null && mouse.leftButton.isPressed)
            {
                if ((pointer - _pressPoint).magnitude >= DragThresholdPixels)
                {
                    var view = _pressed;
                    _pressed = null;
                    Begin(view);
                }
            }
            else if (!mouse.leftButton.isPressed)
            {
                _pressed = null;
            }
        }
    }
}
