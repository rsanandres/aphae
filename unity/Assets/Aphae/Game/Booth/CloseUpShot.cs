using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Where the camera goes to look someone in the face. Everything comes
    /// from the person: the bubble anchor says where the head is, the way
    /// they face says which side to film from, and the distance from hip to
    /// anchor says how big they are. No set or character is named here.
    /// </summary>
    public readonly struct CloseUpShot
    {
        public const float FieldOfView = 30f, NearClip = 0.1f;

        // All in lengths of hip to anchor, so a bigger or smaller cast frames the same.
        const float FaceBelowAnchor = 0.45f; // middle of the face
        const float FrameHeight = 1.3f;      // lap to just over the hair
        const float FrameWidth = 1.1f;       // what a narrow window must still hold
        const float InterviewWidth = 1.9f;  // include the cue cards and the outer edge of the viewer
        const float FaceAboveMiddle = 0.14f; // leaves the bottom of the picture to the caption
        const float ReachInFront = 0.5f;     // knees, hands and chair arms belong to the shot

        public readonly Vector3 Face, Position;
        public readonly Quaternion Rotation;
        /// <summary>Hip to anchor, in world units.</summary>
        public readonly float Size;
        readonly float _distance;

        public CloseUpShot(Vector3 anchor, Vector3 forward, float size, float aspect, bool interview = false)
        {
            Size = Mathf.Max(size, 0.01f);
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.back;
            Face = anchor + Vector3.down * (Size * FaceBelowAnchor);
            float width = interview ? InterviewWidth : FrameWidth;
            float height = Mathf.Max(FrameHeight, width / Mathf.Max(aspect, 0.1f)) * Size;
            _distance = height * 0.5f / Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
            Position = Face + forward * _distance + Vector3.down * (Size * FaceAboveMiddle);
            Rotation = Quaternion.LookRotation(-forward, Vector3.up);
            if (interview)
            {
                // Look over the cards, leaving the near edge clear of the caption.
                Position = Face + forward * _distance + Vector3.up * (Size * .34f);
                Rotation = Quaternion.LookRotation(Face - Vector3.up * (Size * .29f) - Position, Vector3.up);
            }
        }

        public static CloseUpShot Of(AgentView view, float aspect)
        {
            Vector3 anchor = view.Visual.BubbleAnchor.position;
            float hip = view.transform.position.y + view.Visual.HipHeight * Mathf.Abs(view.transform.lossyScale.y);
            float span = view.Visual is ICharacterPortrait portrait ? portrait.PortraitHeight : anchor.y - hip;
            return new CloseUpShot(anchor, view.transform.forward, span, aspect);
        }

        /// <summary>The part of the picture in front of the person, as planes to test against and the box around it.</summary>
        public Bounds Corridor(float aspect, Plane[] planes)
        {
            // A view matrix looks down -Z; the transform looks down +Z.
            Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(Position, Rotation, Vector3.one).inverse;
            float far = Mathf.Max(_distance - Size * ReachInFront, NearClip * 2f);
            GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(FieldOfView, aspect, NearClip, far) * view, planes);
            var box = new Bounds(Position, Vector3.zero);
            float up = far * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad), side = up * aspect;
            foreach (float x in new[] { -side, side })
            foreach (float y in new[] { -up, up })
                box.Encapsulate(Position + Rotation * new Vector3(x, y, far));
            return box;
        }

        /// <summary>True when something this size would be in the picture in front of the person.</summary>
        public bool Blocks(Bounds bounds, Plane[] corridor, Bounds box)
        {
            // A room or a booth made as one piece is around them, not in front of them.
            if (bounds.Contains(Face))
                return false;
            // The planes alone also catch big things that only pass below or behind, such as a floor.
            if (box.Intersects(bounds) && GeometryUtility.TestPlanesAABB(corridor, bounds))
                return true;
            // Nearer than the corridor reaches, only the face itself has to be clear.
            float spread = Size * 0.15f;
            return Crosses(bounds, Face) ||
                Crosses(bounds, Face + Rotation * new Vector3(spread, spread, 0f)) || Crosses(bounds, Face + Rotation * new Vector3(-spread, spread, 0f)) ||
                Crosses(bounds, Face + Rotation * new Vector3(spread, -spread, 0f)) || Crosses(bounds, Face + Rotation * new Vector3(-spread, -spread, 0f));
        }

        bool Crosses(Bounds bounds, Vector3 point)
        {
            Vector3 line = point - Position;
            return bounds.IntersectRay(new Ray(Position, line.normalized), out float at) && at < line.magnitude - Size * 0.25f;
        }
    }

    /// <summary>
    /// Keeps a close-up clear: hides whatever stands between the camera and
    /// the person, such as a studio camera or someone walking by, and puts
    /// all of it back afterwards. It only stops things being drawn, so
    /// nothing else that switches them on or off is disturbed.
    /// </summary>
    public sealed class CloseUpClearing
    {
        readonly Plane[] _corridor = new Plane[6];
        readonly List<Renderer> _scenery = new List<Renderer>();
        readonly List<(AgentView view, Renderer[] parts)> _others = new List<(AgentView, Renderer[])>();
        readonly HashSet<Renderer> _hidden = new HashSet<Renderer>();

        public int HiddenCount => _hidden.Count;

        public void Begin(AgentView subject, IReadOnlyList<AgentView> cast)
        {
            End();
            var people = new HashSet<Renderer>(subject.GetComponentsInChildren<Renderer>(true));
            foreach (var view in cast)
            {
                if (view == null || view == subject)
                    continue;
                var parts = view.GetComponentsInChildren<Renderer>(true);
                _others.Add((view, parts));
                people.UnionWith(parts);
            }
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                // Dust from someone's footsteps can drift past the lens, and the bounds of particles say little.
                if (renderer is ParticleSystemRenderer)
                    Hide(renderer, true);
                else if (!people.Contains(renderer))
                    _scenery.Add(renderer);
            }
        }

        /// <summary>False when part of the set has been swapped out, so Begin has to run again.</summary>
        public bool Apply(in CloseUpShot shot, float aspect)
        {
            Bounds box = shot.Corridor(aspect, _corridor);
            foreach (var renderer in _scenery)
            {
                if (renderer == null)
                    return false;
                Hide(renderer, shot.Blocks(renderer.bounds, _corridor, box));
            }
            // A person goes or stays whole: half of someone is worse than either.
            foreach (var (view, parts) in _others)
            {
                if (view == null)
                    return false;
                bool blocks = false;
                foreach (var part in parts)
                    blocks |= part != null && part.gameObject.activeInHierarchy && shot.Blocks(part.bounds, _corridor, box);
                foreach (var part in parts)
                    if (part != null)
                        Hide(part, blocks);
            }
            return true;
        }

        void Hide(Renderer renderer, bool hide)
        {
            if (hide ? _hidden.Add(renderer) : _hidden.Remove(renderer))
                renderer.forceRenderingOff = hide;
        }

        public void End()
        {
            foreach (var renderer in _hidden)
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            _hidden.Clear();
            _scenery.Clear();
            _others.Clear();
        }
    }
}
