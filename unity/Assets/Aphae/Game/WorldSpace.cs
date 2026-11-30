using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The sim works in the Godot project's world pixels: origin top-left,
    /// y pointing down, 16 pixels per tile. Unity's scene is y-up at 16
    /// pixels per unit, centred on the 320x180 view.
    /// </summary>
    public static class WorldSpace
    {
        public const float PixelsPerUnit = Config.TileSize;

        public static Vector3 ToUnity(Vector2 simPixels, float z = 0f)
        {
            return new Vector3(
                (simPixels.x - Config.ViewWidth * 0.5f) / PixelsPerUnit,
                (Config.ViewHeight * 0.5f - simPixels.y) / PixelsPerUnit,
                z);
        }

        public static Vector2 ToSim(Vector3 unity)
        {
            return new Vector2(
                unity.x * PixelsPerUnit + Config.ViewWidth * 0.5f,
                Config.ViewHeight * 0.5f - unity.y * PixelsPerUnit);
        }

        /// <summary>Lower on screen draws in front, like Godot's y-sort.</summary>
        public static int SortingOrder(float simY) => Mathf.RoundToInt(simY);
    }
}
