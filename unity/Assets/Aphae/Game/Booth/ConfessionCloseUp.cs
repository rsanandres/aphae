using System.Collections.Generic;
using Aphae.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aphae.Game
{
    /// <summary>What the camera does when someone sits down to confess.</summary>
    public enum ConfessionCamera
    {
        Always,
        Ask,
        Never,
    }

    /// <summary>
    /// The confession close-up: when to cut to the person in the booth, when
    /// to offer it, and when to give the player their view back. It listens
    /// to the simulation on screen and never changes it.
    ///
    /// The close-up is a second virtual camera. The player's own camera is
    /// never moved for it, so cutting back is exactly the view they had, and
    /// the input that ends a close-up acts on that view.
    /// </summary>
    [DefaultExecutionOrder(-50)] // before selection and menus, so Escape is ours first
    public sealed class ConfessionCloseUp : MonoBehaviour
    {
        const string PrefsKey = "aphae.confession_camera";
        // The player is still steering if they touched the camera this recently: do not cut in on them.
        const float SteeringSeconds = 0.25f;

        sealed class Visit
        {
            public Confession Confession;
            public bool MayCut;    // by itself: it began in front of the player, who has not left it
            public string Line;
            public bool Admission;
            public float LineLeft; // game seconds
        }

        GameRoot _root;
        Simulation _sim;
        CinemachineCamera _camera;
        ConfessionOverlay _overlay;
        ConfessionCamera _mode;
        Visit _shown;
        AgentView _subject;
        Vector3 _anchor, _forward;
        float _size;
        readonly List<Visit> _visits = new List<Visit>();
        readonly CaptionQueue _captions = new CaptionQueue();
        readonly CloseUpClearing _clearing = new CloseUpClearing();
        readonly List<CanvasGroup> _roomUi = new List<CanvasGroup>();

        public bool Active => _shown != null;
        /// <summary>Who is in the close-up, or null.</summary>
        public AgentView Subject => _subject;
        public ConfessionOverlay Overlay => _overlay;
        public CaptionQueue Captions => _captions;
        public CloseUpClearing Clearing => _clearing;

        internal bool PersistSettings { get; set; } = true;

        /// <summary>The player's choice, saved like the other settings.</summary>
        public ConfessionCamera Mode
        {
            get => _mode;
            set
            {
                _mode = value;
                if (PersistSettings)
                    PlayerPrefs.SetInt(PrefsKey, (int)value);
                Refresh();
            }
        }

        public static ConfessionCloseUp Create(GameRoot root)
        {
            var go = new GameObject("Confession Camera");
            go.transform.SetParent(root.transform, false);
            var closeUp = go.AddComponent<ConfessionCloseUp>();
            closeUp.Init(root);
            return closeUp;
        }

        void Init(GameRoot root)
        {
            _root = root;
            _mode = (ConfessionCamera)Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, (int)ConfessionCamera.Ask), 0, 2);

            _camera = gameObject.AddComponent<CinemachineCamera>();
            _camera.Priority = 10;
            var lens = _camera.Lens;
            lens.FieldOfView = CloseUpShot.FieldOfView;
            lens.NearClipPlane = CloseUpShot.NearClip;
            lens.FarClipPlane = 200f;
            _camera.Lens = lens;
            _camera.enabled = false;
            // A cut, both ways. The player's own camera does its easing elsewhere.
            root.CameraRig.Camera.GetComponent<CinemachineBrain>().DefaultBlend =
                new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);

            _overlay = ConfessionOverlay.Create(root.Hud.transform);
            _overlay.PromptClicked += OnPromptClicked;
            foreach (var layer in new Component[] { root.Labels, root.Bubbles, root.Floating, root.Inspector, root.Producer })
                _roomUi.Add(layer.gameObject.AddComponent<CanvasGroup>());

            root.CameraRig.Model.Moving += Leave;
            root.Selection.Changed += _ => Leave();
            root.Loop.StateChanged += (_, state) =>
            {
                if (state != RunState.Playing)
                    Leave();
            };
            Rebind(root.ActiveSim);
        }

        /// <summary>Follow the simulation now on screen. What the last one was showing is over.</summary>
        public void Rebind(Simulation sim)
        {
            Leave();
            _captions.Clear();
            if (_sim != null)
            {
                _sim.Secrets.ConfessionStarted -= OnStarted;
                _sim.Secrets.BoothLine -= OnLine;
                _sim.Secrets.ConfessionEnded -= OnEnded;
            }
            _sim = sim;
            sim.Secrets.ConfessionStarted += OnStarted;
            sim.Secrets.BoothLine += OnLine;
            sim.Secrets.ConfessionEnded += OnEnded;
            // Nobody who sat down before this change of set is cut to. They can still be looked in on.
            foreach (var visit in _visits)
                visit.MayCut = false;
            // An end that came while the set was off screen was never heard.
            _visits.RemoveAll(visit => Holds(sim.Agents, visit.Confession.Agent) && !Holds(sim.Secrets.InBooth, visit.Confession));
            foreach (var confession in sim.Secrets.InBooth)
                if (!_visits.Exists(visit => visit.Confession == confession))
                    _visits.Add(new Visit { Confession = confession });
            Refresh();
        }

        // --- What the sim reports ---

        void OnStarted(Confession confession)
        {
            _visits.Add(new Visit { Confession = confession, MayCut = _root.Loop.IsPlaying });
            Refresh();
        }

        void OnLine(Confession confession, string line, float seconds)
        {
            var visit = _visits.Find(v => v.Confession == confession);
            if (visit == null)
                return;
            visit.Line = line;
            visit.Admission = confession.Speaking;
            visit.LineLeft = seconds;
            // A cut that is still waiting already has its caption, so nothing they say can be missed.
            if (visit == _shown || CutsByItself(visit))
                Say(visit);
        }

        void OnEnded(Confession confession)
        {
            var visit = _visits.Find(v => v.Confession == confession);
            if (visit == null)
                return;
            _visits.Remove(visit);
            _captions.StopTalking(visit);
            // Back on time. What has not been read yet finishes over the player's own view.
            if (visit == _shown)
                CutBack();
            Refresh();
        }

        // --- What the player does ---

        void OnPromptClicked()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null); // or Enter would press it again later
            var visit = OnOffer();
            if (visit != null && _root.Loop.IsPlaying)
                CutTo(visit);
            Refresh();
        }

        /// <summary>The player has had enough: back to their view, and no cutting in again for this confession.</summary>
        public void Leave()
        {
            if (_shown == null)
                return;
            _shown.MayCut = false;
            _captions.Clear();
            CutBack();
            Refresh();
        }

        // --- The cut ---

        Visit OnOffer() => _visits.Find(visit => IsHere(visit.Confession));

        bool CutsByItself(Visit visit) => visit.MayCut && _mode == ConfessionCamera.Always && _root.Loop.IsPlaying && !BehindACard;

        // An episode's card is up, and the booth waits behind it.
        bool BehindACard => _root.Episode != null && _root.Episode.CardUp;

        bool IsHere(Confession confession) => Holds(_sim.Secrets.InBooth, confession) && _root.ViewOf(confession.Agent) != null;

        static bool Holds<T>(IReadOnlyList<T> list, T wanted) where T : class
        {
            foreach (var each in list)
                if (each == wanted)
                    return true;
            return false;
        }

        void Refresh()
        {
            var visit = _shown == null ? OnOffer() : null;
            // The last person's words may still be up. Cutting now would put this face over them.
            bool wordsMatch = visit == null || !_captions.Busy || _captions.Owner == visit;
            if (visit != null && CutsByItself(visit) && wordsMatch &&
                !_root.Drag.IsDragging && Time.time - _root.CameraRig.SteeredAt > SteeringSeconds)
            {
                CutTo(visit);
                visit = null;
            }
            _overlay.ShowPrompt(visit != null && _mode != ConfessionCamera.Never && _root.Loop.State != RunState.Title && !BehindACard);
            ShowCaption();
        }

        void CutTo(Visit visit)
        {
            _shown = visit;
            _subject = _root.ViewOf(visit.Confession.Agent);
            // They may still be sliding into the chair. Nobody sees that across a cut.
            _subject.Step(1f);
            _subject.Snap();
            var pose = CloseUpShot.Of(_subject, 1f);
            _anchor = _subject.Visual.BubbleAnchor.position;
            _forward = _subject.transform.forward;
            _size = pose.Size;

            _clearing.Begin(_subject, _root.AgentViews);
            ShowRoomUi(false);
            _root.Drag.InputEnabled = false;
            _camera.enabled = true;
            Aim();
            SnapWalls();
            if (visit.LineLeft > 0f && !_captions.Has(visit))
                Say(visit);
        }

        void CutBack()
        {
            _shown = null;
            _subject = null;
            _camera.enabled = false;
            _clearing.End();
            ShowRoomUi(true);
            _root.Drag.InputEnabled = _root.Loop.IsPlaying && _root.AllowFurnitureDrag;
            // Now, not when Cinemachine next runs, so names and bubbles are placed from the right view this frame.
            var rig = _root.CameraRig;
            rig.Camera.transform.SetPositionAndRotation(rig.Model.Position, rig.Model.Rotation);
            rig.Camera.fieldOfView = rig.VirtualCamera.Lens.FieldOfView;
            _root.Styles.FocusPoint = rig.Model.Focus;
            SnapWalls();
        }

        void Aim()
        {
            var camera = _root.CameraRig.Camera;
            // The head is where it was when they sat down: a nod must not shake the camera.
            var shot = new CloseUpShot(_anchor, _forward, _size, camera.aspect);
            transform.SetPositionAndRotation(shot.Position, shot.Rotation);
            camera.transform.SetPositionAndRotation(shot.Position, shot.Rotation);
            camera.fieldOfView = CloseUpShot.FieldOfView;
            _root.Styles.FocusPoint = shot.Face;
            if (!_clearing.Apply(shot, camera.aspect))
            {
                _clearing.Begin(_subject, _root.AgentViews);
                _clearing.Apply(shot, camera.aspect);
            }
        }

        // The office lowers the walls on the camera's side. A cut should not show them moving.
        void SnapWalls()
        {
            if (_root.Cutaway != null && _root.Cutaway.isActiveAndEnabled)
                _root.Cutaway.Apply(snap: true);
        }

        void ShowRoomUi(bool show)
        {
            foreach (var group in _roomUi)
            {
                group.alpha = show ? 1f : 0f;
                group.blocksRaycasts = show;
            }
        }

        void Say(Visit visit)
        {
            _captions.Say(visit, visit.Confession.Agent.Name, visit.Line, visit.Admission, visit.LineLeft);
            ShowCaption();
        }

        void ShowCaption()
        {
            bool inspector = !Active && _root.Inspector.Visible;
            // The producer is hidden with the rest of the room during the close-up, so it takes no room.
            float right = !Active && _root.Producer != null ? _root.Producer.RightReserve : 0f;
            _overlay.ShowCaption(_captions.Name, _captions.Text, inspector ? AgentInspector.Width : 0f, right);
            _root.Bubbles.Muted = _captions.Owner is Visit visit ? _root.ViewOf(visit.Confession.Agent) : null;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (Active && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                _root.Selection.TakeEscape();
                Leave();
            }

            float gameDelta = Time.deltaTime * _sim.Clock.CurrentSpeed;
            _captions.Tick(Time.deltaTime, gameDelta);
            foreach (var visit in _visits)
            {
                if (!IsHere(visit.Confession))
                    continue;
                visit.LineLeft -= gameDelta;
                // They gesture while they have something to say, and as long as the close-up is still showing it.
                _root.ViewOf(visit.Confession.Agent).SetSpeaking(visit.LineLeft > 0f || (visit == _shown && _captions.Has(visit)));
            }
            Refresh();
        }

        // After everyone has had their say this frame, and before the bubbles are placed.
        void LateUpdate()
        {
            if (Active)
                Aim(); // the room's bubbles are hidden, so no caption is in their way
            else
                MakeWayForTheRoom();
        }

        // Someone who has left the booth and is talking again keeps their bubble. What they said in there goes first.
        void MakeWayForTheRoom()
        {
            bool dropped = false;
            while (_captions.Owner is Visit visit && TalksInTheRoom(visit.Confession.Agent))
            {
                _captions.Drop(visit);
                dropped = true;
            }
            if (dropped)
                ShowCaption();
        }

        // The bubble of someone in the booth is what the caption says.
        bool TalksInTheRoom(AgentSim agent)
        {
            foreach (var confession in _sim.Secrets.InBooth)
                if (confession.Agent == agent)
                    return false;
            var view = _root.ViewOf(agent);
            return view != null && _root.Bubbles.FrameFor(view) != null;
        }
    }
}
