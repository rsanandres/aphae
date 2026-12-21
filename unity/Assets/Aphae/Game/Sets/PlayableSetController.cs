using System;
using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Aphae.Game
{
    /// <summary>
    /// Switches the live simulation between the code office and every data set.
    /// Play starts on the default set. A booth is a station in that set's file.
    /// </summary>
    public sealed class PlayableSetController : MonoBehaviour
    {
        public const string DefaultSetId = "studio";
        public const string VelvetSetId = "velvet";
        public const string PoolSetId = "pool";
        public const string StoryRoomSetId = "story_room";
        public const string OfficeSetId = "office";

        GameRoot _root;
        StyleAssets _assets;
        VisualLibrary _visuals;
        Light _sun;
        Volume _volume;
        PlayableSetStage _stage;
        PlayableSetDefinition _definition;
        Simulation _activitiesSim;
        DuetButton _duetButton;
        bool _paper, _officeVisited;
        readonly Dictionary<string, Simulation> _sims = new Dictionary<string, Simulation>();

        public string ActiveSetId { get; private set; } = OfficeSetId;
        public bool IsOffice => ActiveSetId == OfficeSetId;
        public bool AllowFurnitureDrag => IsOffice || (_definition != null && _definition.allowFurnitureDrag);
        public PlayableSetDefinition ActiveDefinition => _definition;
        public string CurrentLookName => _paper ? "Paper" : "Night";

        public static PlayableSetController Create(GameRoot root, StyleAssets assets, VisualLibrary visuals, Light sun, Volume volume, SavedGame saved = null)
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
            if (saved != null)
                foreach (var place in saved.Places)
                    if (place.Id == OfficeSetId)
                        controller._officeVisited = true; // the root has that one
                    else
                        controller._sims[place.Id] = place.Sim;
            controller.Activate(saved != null ? saved.Place : DefaultSetId);
            return controller;
        }

        /// <summary>Every place the player has been to, as it is now.</summary>
        public List<SavedGame.PlayedPlace> Visited()
        {
            var places = new List<SavedGame.PlayedPlace>(_sims.Count + 1);
            foreach (var one in _sims)
                places.Add(new SavedGame.PlayedPlace(one.Key, one.Value));
            if (_officeVisited)
                places.Add(new SavedGame.PlayedPlace(OfficeSetId, _root.Sim));
            return places;
        }

        void LateUpdate()
        {
            if (_duetButton != null) _duetButton.Refresh();
        }

        public void Toggle()
        {
            if (_root.Episode != null && _root.Episode.Running)
                return; // an episode stays where it is
            var ids = DataSetIds();
            if (ids.Count == 0)
            {
                Activate(OfficeSetId);
                return;
            }
            if (IsOffice)
            {
                Activate(ids[0]);
                return;
            }
            int index = ids.IndexOf(ActiveSetId);
            Activate(index < 0 || index >= ids.Count - 1 ? OfficeSetId : ids[index + 1]);
        }

        /// <summary>Show a set with this simulation of it, which is the set's own from now on.</summary>
        public void Show(string setId, Simulation sim)
        {
            _sims[setId] = sim;
            Activate(setId);
        }

        public void Activate(string setId, bool snapCamera = true)
        {
            _root.Drag?.Cancel();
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
            if (_definition?.supportedLooks == null || keyboard == null)
                return;
            if (keyboard.tabKey.wasPressedThisFrame)
            {
                var looks = _definition.supportedLooks;
                if (looks.Length == 0)
                    return;
                int next = (LookIndex() + 1) % looks.Length;
                SelectLook(looks[next]);
                return;
            }
            if (keyboard.digit1Key.wasPressedThisFrame)
                SelectLookAt(0);
            else if (keyboard.digit2Key.wasPressedThisFrame)
                SelectLookAt(1);
        }

        public void SelectLook(string name)
        {
            if (_definition?.supportedLooks == null || string.IsNullOrEmpty(name))
                return;
            bool listed = false;
            foreach (string look in _definition.supportedLooks)
                if (look == name)
                    listed = true;
            if (!listed)
                return;
            if (name == "Paper")
                _paper = true;
            else if (name == "Night")
                _paper = false;
            else
                return;
            PlayerPrefs.SetString(LookKey(_definition), name);
            _stage?.SetPaper(_paper);
            _root.Hud?.ShowBanner(name);
            _root.Shell?.RefreshLook();
        }

        /// <summary>Show a listed look without writing the saved one.</summary>
        public void PreviewLook(string name)
        {
            if (_definition?.supportedLooks == null || string.IsNullOrEmpty(name))
                return;
            bool listed = false;
            foreach (string look in _definition.supportedLooks)
                if (look == name)
                    listed = true;
            if (!listed)
                return;
            if (name == "Paper")
                _paper = true;
            else if (name == "Night")
                _paper = false;
            else
                return;
            _stage?.SetPaper(_paper);
        }

        /// <summary>Play, Home, and a return to this set all use the camera saved in its data.</summary>
        public void ApplySavedView(bool snap)
        {
            if (_definition == null)
            {
                _root.CameraRig.FrameOffice(snap);
                return;
            }
            var cam = _definition.camera;
            var focus = new Vector3(cam.focusX, cam.focusY, cam.focusZ);
            _root.CameraRig.ApplyFraming(
                cam.defaultYaw, cam.defaultPitch, cam.defaultDistance, focus, cam.fieldOfView,
                new Vector2(cam.panHalfExtentX, cam.panHalfExtentZ), cam.followDistance,
                cam.minDistance, cam.maxDistance, snap);
            _root.CameraRig.HomeBookmark = new CameraBookmark(_definition.id, cam.defaultYaw, cam.defaultPitch, cam.defaultDistance, focus);
        }

        void ActivateOffice(bool snapCamera)
        {
            ActiveSetId = OfficeSetId;
            _officeVisited = true;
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
            _paper = SavedLook(def) == "Paper";
            if (!_sims.TryGetValue(setId, out var sim))
            {
                sim = PlayableSetBuilder.CreateSimulation(def, _root.RunSeed);
                _sims[setId] = sim;
            }
            EnsureStage(def);
            _stage.ShowCards(sim.Activities?.Cards);
            ShowDataPresentation();
            float scale = def.primitiveCharacterScale > 0f ? def.primitiveCharacterScale : 1f;
            RebuildViews(sim, _stage, scale);
            ApplySavedView(snapCamera);
        }

        void SelectLookAt(int index)
        {
            var looks = _definition.supportedLooks;
            if (looks == null || index < 0 || index >= looks.Length)
                return;
            SelectLook(looks[index]);
        }

        int LookIndex()
        {
            var looks = _definition.supportedLooks;
            string name = CurrentLookName;
            for (int i = 0; i < looks.Length; i++)
                if (looks[i] == name)
                    return i;
            return 0;
        }

        // Each set keeps the look the player picked for it, next to the office's own saved look.
        static string LookKey(PlayableSetDefinition def) => "aphae.look." + def.id;

        static string SavedLook(PlayableSetDefinition def)
        {
            string saved = PlayerPrefs.GetString(LookKey(def), def.defaultLook);
            return def.supportedLooks != null && Array.IndexOf(def.supportedLooks, saved) >= 0 ? saved : def.defaultLook;
        }

        static List<string> DataSetIds()
        {
            var assets = Resources.LoadAll<TextAsset>("Data/sets");
            var entries = new List<(string id, int order)>(assets.Length);
            foreach (var asset in assets)
            {
                if (asset == null || string.IsNullOrEmpty(asset.name))
                    continue;
                var def = PlayableSetDefinition.FromJson(asset.text);
                entries.Add((asset.name, def != null ? def.order : 0));
            }
            entries.Sort((a, b) => PlayableSetDefinition.CompareOrder(a.id, a.order, b.id, b.order));
            var ids = new List<string>(entries.Count);
            foreach (var entry in entries)
                ids.Add(entry.id);
            return ids;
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
            _stage.SetPaper(_paper);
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
            // On Continue the root is still creating this controller. Pass the place directly.
            _root.RebindPlayableWorld(sim, views, ActiveSetId);
            WireActivities(sim);
        }

        void WireActivities(Simulation sim)
        {
            if (_activitiesSim != null && _activitiesSim.Activities != null)
                _activitiesSim.Activities.Remarked -= OnActivityRemark;
            if (_activitiesSim?.Duet != null)
                _activitiesSim.Duet.Remarked -= OnActivityRemark;
            _activitiesSim = sim;
            if (sim?.Duet != null)
            {
                sim.Duet.Remarked += OnActivityRemark;
                if (_duetButton == null && _root.Hud != null)
                    _duetButton = DuetButton.Create(_root);
            }
            if (_activitiesSim != null && _activitiesSim.Activities != null)
                _activitiesSim.Activities.Remarked += OnActivityRemark;
        }

        void OnActivityRemark(AgentSim speaker, string line, string tone)
        {
            var view = _root.ViewOf(speaker);
            if (view != null && _root.Bubbles != null)
                _root.Bubbles.Show(view, line, Config.ConversationLineDuration, tone);
        }

        void OnDestroy() => WireActivities(null);
    }
}
