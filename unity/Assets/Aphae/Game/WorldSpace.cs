using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The sim works in the Godot project's world pixels: origin top-left,
    /// y pointing down, 16 pixels per tile. The scene lays that out on the
    /// XZ plane at 16 pixels per unit, centred on the 320x180 view, with
    /// the top of the Godot view (the back wall) toward +Z.
    /// </summary>
    public static class WorldSpace
    {
        public const float PixelsPerUnit = Config.TileSize;

        public static Vector3 ToUnity(Vector2 simPixels, float height = 0f)
        {
            return new Vector3(
                (simPixels.x - Config.ViewWidth * 0.5f) / PixelsPerUnit,
                height,
                (Config.ViewHeight * 0.5f - simPixels.y) / PixelsPerUnit);
        }

        public static Vector2 ToSim(Vector3 unity)
        {
            return new Vector2(
                unity.x * PixelsPerUnit + Config.ViewWidth * 0.5f,
                Config.ViewHeight * 0.5f - unity.z * PixelsPerUnit);
        }

        /// <summary>A length in sim pixels as scene units.</summary>
        public static float Units(float simPixels) => simPixels / PixelsPerUnit;

        /// <summary>A sim direction (y down) as a scene direction on the floor plane.</summary>
        public static Vector3 Direction(Vector2 simDirection) => new Vector3(simDirection.x, 0f, -simDirection.y);
    }
}
