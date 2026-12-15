using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Aphae.Game
{
    /// <summary>
    /// Switches the live simulation between the code office and a data set.
    /// Play starts on the default set. The booth is only a walk target here.
    /// </summary>
    public sealed class PlayableSetController : MonoBehaviour
    {
        public const string DefaultSetId = "studio";
        public const string OfficeSetId = "office";

        GameRoot _root;
        StyleAssets _assets;
        VisualLibrary _visuals;
        Light _sun;
        Volume _volume;
        PlayableSetStage _stage;
        PlayableSetDefinition _definition;
        bool _paper;
        readonly Dictionary<string, Simulation> _sims = new Dictionary<string, Simulation>();

        public string ActiveSetId { get; private set; } = OfficeSetId;
        public bool IsOffice => ActiveSetId == OfficeSetId;
        public bool AllowFurnitureDrag => IsOffice;
        public PlayableSetDefinition ActiveDefinition => _definition;

        public static PlayableSetController Create(GameRoot root, StyleAssets assets, VisualLibrary visuals, Light sun, Volume volume)
        {
            var go = new GameObject("Playable Sets");
            go.transform.SetParent(root.transform, false);
            var controller = go.AddComponent<PlayableSetController>();
            controller._root = root;
            controller._assets = assets;
            controller._visuals = visuals;
            controller._sun = sun;
            controller._volume = volume;
            if (root.Hud != null)
                root.Hud.SetToggleRequested += controller.Toggle;
            controller.Activate(DefaultSetId);
            return controller;
        }

        public void Toggle() => Activate(IsOffice ? DefaultSetId : OfficeSetId);

        public void Activate(string setId, bool snapCamera = true)
        {
            if (setId == OfficeSetId || string.IsNullOrEmpty(setId))
                ActivateOffice(snapCamera);
            else
                ActivateData(setId, snapCamera);
            _root.Hud?.SetActiveSetName(IsOffice ? "Office" : (_definition != null && !string.IsNullOrEmpty(_definition.displayName) ? _definition.displayName : setId));
            if (_root.Shell != null)
                _root.Shell.Refresh(instant: true);
        }

        /// <summary>
        /// Put the lights and the post stack back after the gallery, without
        /// moving the camera or rewriting the saved look.
        /// </summary>
        public void RestorePresentation()
        {
            if (IsOffice)
                ShowOfficePresentation();
            else if (_stage != null)
                ShowDataPresentation();
        }

        public void HandleLookKeys(Keyboard keyboard)
        {
            if (_definition == null || keyboard == null)
                return;
            bool night = keyboard.digit1Key.wasPressedThisFrame;
            bool paper = keyboard.digit2Key.wasPressedThisFrame;
            bool tab = keyboard.tabKey.wasPressedThisFrame;
            if (!night && !paper && !tab)
                return;
            _paper = tab ? !_paper : paper;
            _stage?.SetPaper(_paper);
            _root.Hud?.ShowBanner(_paper ? "Paper" : "Night");
        }

        void ActivateOffice(bool snapCamera)
        {
            ActiveSetId = OfficeSetId;
            _definition = null;
            if (_stage != null)
                _stage.gameObject.SetActive(false);
            ShowOfficePresentation();
            _root.CameraRig.FrameOffice(snapCamera);
            RebuildViews(_root.Sim, placement: null, scale: 1f);
        }

        void ActivateData(string setId, bool snapCamera)
        {
            var def = _definition != null && _definition.id == setId ? _definition : PlayableSetDefinition.Load(setId);
            if (def == null)
            {
                Debug.LogError($"[set] no data for '{setId}', staying in the office");
                ActivateOffice(snapCamera);
                return;
            }
            ActiveSetId = setId;
            _definition = def;
            _paper = def.defaultLook == "Paper";
            if (!_sims.TryGetValue(setId, out var sim))
            {
                sim = PlayableSetBuilder.CreateSimulation(def, _root.RunSeed);
                _sims[setId] = sim;
            }
            EnsureStage(def);
            ShowDataPresentation();
            float scale = def.primitiveCharacterScale > 0f ? def.primitiveCharacterScale : 1f;
            RebuildViews(sim, _stage, scale);
            var cam = def.camera;
            var focus = new Vector3(cam.focusX, cam.focusY, cam.focusZ);
            _root.CameraRig.ApplyFraming(
                cam.defaultYaw, cam.defaultPitch, cam.defaultDistance, focus, cam.fieldOfView,
                new Vector2(cam.panHalfExtentX, cam.panHalfExtentZ), cam.followDistance, snapCamera);
            _root.CameraRig.HomeBookmark = new CameraBookmark(def.id, cam.defaultYaw, cam.defaultPitch, cam.defaultDistance, focus);
        }

        void EnsureStage(PlayableSetDefinition def)
        {
            if (_stage != null && _stage.SetId == def.id)
            {
                _stage.gameObject.SetActive(true);
                _stage.SetPaper(_paper);
                return;
            }
            if (_stage != null)
                Destroy(_stage.gameObject);
            _stage = PlayableSetStage.Create(transform, def, _root.CameraRig.Camera, _assets);
        }

        void ShowOfficePresentation()
        {
            if (_sun != null)
                _sun.enabled = true;
            if (_volume != null)
                _volume.enabled = true;
            _root.Office.gameObject.SetActive(true);
            _root.Styles.Apply(_root.Styles.CurrentIndex);
        }

        void ShowDataPresentation()
        {
            _root.Office.gameObject.SetActive(false);
            if (_sun != null)
                _sun.enabled = false;
            if (_volume != null)
                _volume.enabled = false;
            _stage.gameObject.SetActive(true);
            _stage.ApplyLook();
        }

        void RebuildViews(Simulation sim, IStationPlacement placement, float scale)
        {
            var root = _root.AgentsRoot;
            for (int i = root.childCount - 1; i >= 0; i--)
                Destroy(root.GetChild(i).gameObject);

            var views = new List<AgentView>(sim.Agents.Count);
            foreach (var agent in sim.Agents)
            {
                var view = AgentView.Create(root, _root.Styles, sim, placement == null ? _root.Office : null, agent, _visuals);
                if (placement != null)
                    view.ApplySetPlacement(placement, scale);
                views.Add(view);
            }
            _root.RebindPlayableWorld(sim, views);
        }
    }
}
