using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Drops whichever walls stand between the camera and the room, like a
    /// dollhouse with its near sides open, and raises them again when the
    /// camera moves round.
    /// </summary>
    public sealed class WallCutaway : MonoBehaviour
    {
        const float LowerAbove = 0.3f, RaiseBelow = 0.15f;

        Room _room;
        Transform _camera;

        public static WallCutaway Create(Room room, Transform camera)
        {
            var cutaway = room.gameObject.AddComponent<WallCutaway>();
            cutaway._room = room;
            cutaway._camera = camera;
            return cutaway;
        }

        /// <summary>
        /// A wall comes down when the camera is on its outside. The two
        /// thresholds differ so a wall seen edge-on does not flicker.
        /// </summary>
        public static bool ShouldLower(Vector3 wallOutward, Vector3 cameraFromRoomCentre, bool lowered)
        {
            Vector3 flat = new Vector3(cameraFromRoomCentre.x, 0f, cameraFromRoomCentre.z);
            if (flat.sqrMagnitude < 1e-6f)
                return lowered;
            float facing = Vector3.Dot(wallOutward, flat.normalized);
            return lowered ? facing > RaiseBelow : facing > LowerAbove;
        }

        /// <summary>Set every wall for the current camera position.</summary>
        public void Apply(bool snap)
        {
            Vector3 offset = _camera.position - _room.transform.position;
            for (int i = 0; i < _room.Walls.Count; i++)
            {
                var wall = _room.Walls[i];
                bool lower = ShouldLower(wall.Outward, offset, wall.Lowered);
                if (snap)
                    _room.SnapWall(i, lower);
                else
                    _room.SetWallLowered(i, lower);
            }
        }

        void LateUpdate() => Apply(false);
    }
}
