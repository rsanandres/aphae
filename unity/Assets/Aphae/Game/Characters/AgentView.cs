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
        StyledRenderer _ring;
        Vector3 _lastPosition;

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
                ? PrefabCharacter.Create(go.transform, prefab)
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

        /// <summary>True while this agent is the one speaking in a conversation.</summary>
        public void SetSpeaking(bool speaking) => Visual.SetSpeaking(speaking);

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

        public void Step(float realDelta)
        {
            ResolveTarget(out Vector3 position, out Quaternion rotation, out CharacterPose pose);
            transform.position = Vector3.Lerp(transform.position, position, 1f - Mathf.Exp(-MoveSharpness * realDelta));
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, 1f - Mathf.Exp(-TurnSharpness * realDelta));

            float gameSpeed = _sim.Clock.CurrentSpeed;
            bool walking = Agent.State == AgentState.Walking && gameSpeed > 0f;
            Visual.SetPose(pose);
            Visual.SetLocomotion(walking ? 1f : 0f);
            Visual.LookAt(Agent.TalkingTo != null ? WorldSpace.ToUnity(Agent.TalkingTo.Position, 0.9f) : (Vector3?)null);
            Visual.Tick(realDelta * gameSpeed, realDelta);

            if (Selected)
                _ring.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.06f);
            _lastPosition = transform.position;
        }

        void ResolveTarget(out Vector3 position, out Quaternion rotation, out CharacterPose pose)
        {
            position = WorldSpace.ToUnity(Agent.Position);
            Vector3 facing = WorldSpace.Direction(Agent.Facing);
            rotation = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing, Vector3.up) : transform.rotation;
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
