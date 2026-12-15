using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Where a set puts an agent who is using a station, and how sim pixels
    /// land on that set's floor. The office leaves this unset and uses its own anchors.
    /// </summary>
    public interface IStationPlacement
    {
        bool TryGetUsePose(OfficeObject station, out Vector3 position, out Vector3 forward, out CharacterPose pose);
        Vector3 ToWorld(Vector2 sim, float extraHeight);
        Vector3 Direction(Vector2 simDirection);
    }
}
