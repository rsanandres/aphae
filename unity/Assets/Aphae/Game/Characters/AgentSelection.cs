using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aphae.Game
{
    /// <summary>
    /// Click an agent to select them: the camera follows, a ring marks
    /// them, and the inspector opens. Click the floor or press Escape to
    /// let go.
    /// </summary>
    public sealed class AgentSelection : MonoBehaviour
    {
        Camera _camera;
        ObserverCameraRig _rig;
        IReadOnlyList<AgentView> _views;

        public AgentView Selected { get; private set; }
        public AgentView Hovered { get; private set; }
        /// <summary>Set false while something else owns the mouse (dragging furniture, menus).</summary>
        public bool InputEnabled = true;
        /// <summary>The frame on which Escape was used up, so nothing else acts on the same press.</summary>
        public int EscapeHandledFrame { get; private set; } = -1;

        public event Action<AgentView> Changed;

        public static AgentSelection Create(Transform parent, Camera camera, ObserverCameraRig rig, IReadOnlyList<AgentView> views)
        {
            var go = new GameObject("Selection");
            go.transform.SetParent(parent, false);
            var selection = go.AddComponent<AgentSelection>();
            selection._camera = camera;
            selection._rig = rig;
            selection._views = views;
            return selection;
        }

        /// <summary>The agent under a screen point, or null.</summary>
        public AgentView Pick(Vector2 screenPoint)
        {
            Ray ray = _camera.ScreenPointToRay(screenPoint);
            return Physics.Raycast(ray, out var hit, 500f) ? hit.collider.GetComponentInParent<AgentView>() : null;
        }

        public void Select(AgentView view)
        {
            if (view == Selected)
            {
                // A pan or Home lets go of the follow but keeps the selection; clicking them again picks it back up.
                if (view != null)
                    _rig.Model.Follow(() => view.FocusPoint);
                return;
            }
            if (Selected != null)
                Selected.SetSelected(false);
            Selected = view;
            if (view != null)
            {
                view.SetSelected(true);
                _rig.Model.Follow(() => view.FocusPoint);
            }
            else
            {
                _rig.Model.Release();
            }
            Changed?.Invoke(view);
        }

        public void SelectByName(string agentName)
        {
            foreach (var view in _views)
            {
                if (view.Agent.Name == agentName)
                {
                    Select(view);
                    return;
                }
            }
        }

        public void Deselect() => Select(null);

        /// <summary>Something else has acted on this press of Escape.</summary>
        public void TakeEscape() => EscapeHandledFrame = Time.frameCount;

        void Update()
        {
            if (!InputEnabled)
                return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && Selected != null && EscapeHandledFrame != Time.frameCount)
            {
                TakeEscape();
                Deselect();
            }

            var mouse = Mouse.current;
            if (mouse == null)
                return;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Hovered = overUi ? null : Pick(mouse.position.ReadValue());
            if (mouse.leftButton.wasPressedThisFrame && !overUi)
                Select(Hovered);
        }
    }
}
