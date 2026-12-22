using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// One agent in the scene: follows the sim agent's position and facing,
    /// picks the pose that matches what they are doing, and sits them on
    /// whatever furniture they are using.
    /// </summary>
    public sealed class AgentView : MonoBehaviour
    {
        const float MoveSharpness = 14f, TurnSharpness = 9f;

        Simulation _sim;
        OfficeView _office;
        IStationPlacement _placement;
        StyledRenderer _ring;
        Vector3 _lastPosition;
        AgentSim _whispersWith;
        float _whisperLeft;

        public AgentSim Agent { get; private set; }
        public ICharacterVisual Visual { get; private set; }
        public bool Selected { get; private set; }
        /// <summary>A point at chest height, for the camera to follow.</summary>
        public Vector3 FocusPoint => transform.position + Vector3.up * 0.55f;

        public static AgentView Create(Transform parent, StyleManager styles, Simulation sim, OfficeView office,
            AgentSim agent, VisualLibrary library)
        {
            var go = new GameObject(agent.Name);
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<AgentView>();
            view._sim = sim;
            view._office = office;
            view.Agent = agent;

            var prefab = library != null ? library.Find("agent/" + agent.Id) : null;
            view.Visual = prefab != null
                ? (VelvetCharacter.ModelFor(agent.Id) != null && prefab.name == VelvetCharacter.ModelFor(agent.Id)
                    ? (ICharacterVisual)VelvetCharacter.Create(go.transform, prefab, agent.Id)
                    : PrefabCharacter.Create(go.transform, prefab))
                : (ICharacterVisual)PrimitiveCharacter.Create(go.transform, styles, agent.Id, agent.Personality.Color);

            Build.Cylinder(styles, go.transform, "Blob Shadow", 0.24f, 0.01f, new Vector3(0f, 0.012f, 0f),
                Palette.Shadow, kind: SurfaceKind.Transparent, shadows: false);
            // A soft disc under the feet marks the selected agent without shouting over the scene.
            view._ring = Build.Cylinder(styles, go.transform, "Selection Ring", 0.33f, 0.012f, new Vector3(0f, 0.02f, 0f),
                Palette.SelectionRing, kind: SurfaceKind.Transparent, shadows: false);
            view._ring.gameObject.SetActive(false);

            // Picking is the same in every look: a capsule on the root, never the visual mesh.
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.55f, 0f);
            capsule.radius = 0.3f;
            capsule.height = 1.15f;

            view.Snap();
            return view;
        }

        /// <summary>Stand on a data set instead of the code office. Scale is the view root only.</summary>
        public void ApplySetPlacement(IStationPlacement placement, float scale)
        {
            _placement = placement;
            transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
            Snap();
        }

        public void ClearSetPlacement()
        {
            _placement = null;
            transform.localScale = Vector3.one;
            Snap();
        }

        /// <summary>True while this agent is the one speaking in a conversation.</summary>
        public void SetSpeaking(bool speaking) => Visual.SetSpeaking(speaking);

        /// <summary>Lean in towards someone for this many real seconds, or until either of them walks away.</summary>
        public void Whisper(AgentSim with, float seconds)
        {
            _whispersWith = with;
            _whisperLeft = seconds;
        }

        public void SetSelected(bool selected)
        {
            Selected = selected;
            _ring.gameObject.SetActive(selected);
        }

        /// <summary>Jump to the sim agent's position with no easing.</summary>
        public void Snap()
        {
            ResolveTarget(out Vector3 position, out Quaternion rotation, out _);
            transform.SetPositionAndRotation(position, rotation);
            _lastPosition = position;
        }

        void Update() => Step(Time.deltaTime);

        public void Step(float realDelta, float walkRate = 1f)
        {
            ResolveTarget(out Vector3 position, out Quaternion rotation, out CharacterPose pose);
            if (Visual is VelvetCharacter actor && actor.GestureNow != Gesture.None)
            {
                var toward = Vector3.ProjectOnPlane(actor.Face - position, Vector3.up);
                if (toward.sqrMagnitude > .001f) rotation = Quaternion.LookRotation(toward);
            }
            transform.position = Vector3.Lerp(transform.position, position, 1f - Mathf.Exp(-MoveSharpness * realDelta));
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, 1f - Mathf.Exp(-TurnSharpness * realDelta));

            float gameSpeed = _sim.Clock.CurrentSpeed;
            bool walking = Agent.State == AgentState.Walking && gameSpeed > 0f;
            if (Visual is VelvetCharacter velvet)
            {
                velvet.ReadMood(Agent);
                velvet.ReadInterview(_sim, Agent);
                velvet.ReadDuet(_sim.Duet, Agent);
                velvet.ReadArcade((_placement as PlayableSetStage)?.Arcade, _sim, Agent, position);
                if (_placement is PlayableSetStage room && room.SetId == PlayableSetController.StoryRoomSetId)
                    velvet.ReadStory(Agent.UsingObject, _sim.Activities?.IsStuck(Agent) == true);
                else
                    velvet.ReadStory(null, false);
                velvet.ReadPool(Agent, _placement is PlayableSetStage stage && stage.SetId == PlayableSetController.PoolSetId, position);
            }
            Visual.SetPose(pose);
            Visual.SetLocomotion(walking ? 1f : 0f);
            _whisperLeft -= realDelta;
            if (_whispersWith != null && (_whisperLeft <= 0f || Agent.State == AgentState.Walking || _whispersWith.State == AgentState.Walking))
                _whispersWith = null;
            Visual.SetWhispering(_whispersWith != null);
            Vector3? gaze = null;
            var facing = Agent.TalkingTo ?? _whispersWith;
            if (facing != null)
                gaze = _placement != null
                    ? _placement.ToWorld(facing.Position, 1.15f)
                    : WorldSpace.ToUnity(facing.Position, 0.9f);
            Visual.LookAt(gaze);
            Visual.Tick(realDelta * gameSpeed * (walking ? walkRate : 1f), realDelta);

            if (Selected)
                _ring.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.06f);
            _lastPosition = transform.position;
        }

        void ResolveTarget(out Vector3 position, out Quaternion rotation, out CharacterPose pose)
        {
            if (_placement != null)
            {
                position = _placement.ToWorld(Agent.Position, Agent.Height);
                Vector3 facing = _placement.Direction(Agent.Facing);
                rotation = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing, Vector3.up) : transform.rotation;
                pose = Agent.State == AgentState.Walking ? CharacterPose.Walk
                    : Agent.State == AgentState.Talking ? CharacterPose.Talk : CharacterPose.Idle;
                // Face the ladder on the descent as well as the ascent.
                if (_placement is PlayableSetStage stage && stage.SetId == PlayableSetController.PoolSetId && VelvetCharacter.OnLadder(Agent, position))
                    rotation = Quaternion.identity;
                var usedHere = Agent.UsingObject;
                if (usedHere != null && _placement.TryGetUsePose(usedHere, out Vector3 seat, out Vector3 forward, out CharacterPose usePose))
                {
                    pose = usePose;
                    rotation = Quaternion.LookRotation(forward, Vector3.up);
                    // Seats are hip points. Everything else is where the feet stand,
                    // so a new pose does not sink into the floor.
                    position = usePose.IsSeated()
                        ? seat - Vector3.up * (Visual.HipHeight * Mathf.Abs(transform.lossyScale.y))
                        : seat;
                }
                return;
            }

            position = WorldSpace.ToUnity(Agent.Position);
            Vector3 officeFacing = WorldSpace.Direction(Agent.Facing);
            rotation = officeFacing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(officeFacing, Vector3.up) : transform.rotation;
            pose = Agent.State == AgentState.Walking ? CharacterPose.Walk
                : Agent.State == AgentState.Talking ? CharacterPose.Talk : CharacterPose.Idle;

            var used = Agent.UsingObject;
            var view = used != null && _office != null ? _office.ViewOf(used) : null;
            if (view == null)
                return;

            // Using furniture: stand or sit where the furniture says, facing the way it says.
            rotation = view.UseAnchor.rotation;
            switch (used.Type)
            {
                case "desk":
                    pose = CharacterPose.Type;
                    position = view.UseAnchor.position - Vector3.up * Visual.HipHeight;
                    break;
                case "couch":
                    pose = CharacterPose.Sit;
                    position = view.UseAnchor.position - Vector3.up * Visual.HipHeight;
                    break;
                case OfficeObject.ConfessionBooth:
                    pose = CharacterPose.Talk;
                    position = view.UseAnchor.position;
                    break;
                default:
                    pose = CharacterPose.Sip;
                    position = view.UseAnchor.position;
                    break;
            }
        }
    }
}
