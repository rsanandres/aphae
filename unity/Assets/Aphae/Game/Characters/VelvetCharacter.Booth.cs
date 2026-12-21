using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    public sealed partial class VelvetCharacter
    {
        [System.Serializable]
        sealed class InterviewAngles
        {
            public Vector3 Body, Head, ArmLeft, ArmRight;
        }

        [System.Serializable]
        sealed class InterviewPoses
        {
            public InterviewAngles listening, startled, scoff;
        }

        static InterviewPoses _poses;
        GameObject _table, _viewer;
        Confession _visit;

        // The table follows the existing seated rig and shares its scale and orientation.
        // It has no collider, station, or authority over who can use the booth.
        internal void ReadInterview(Simulation sim, AgentSim agent)
        {
            Confession next = null;
            if (agent.UsingObject?.Type == OfficeObject.ConfessionBooth)
                foreach (var item in sim.Secrets.InBooth)
                    if (item.Agent == agent && item.Question != BoothQuestion.None)
                        next = item;
            if (next == _visit) return;
            _visit = next;
            if (next == null)
            {
                if (_table != null) _table.SetActive(false);
                return;
            }
            if (_table == null)
            {
                _poses ??= JsonUtility.FromJson<InterviewPoses>(Resources.Load<TextAsset>("Props/BoothPoses").text);
                _table = Instantiate(Resources.Load<GameObject>("Props/BoothTable"), transform, false);
                foreach (var part in _table.GetComponentsInChildren<Transform>(true))
                    if (part.name == "Evidence") _viewer = part.gameObject;
            }
            _table.SetActive(true);
            if (_viewer != null) _viewer.SetActive(next.Question == BoothQuestion.Press);
        }

        InterviewAngles InterviewPose()
        {
            if (_visit == null) return null;
            if (_visit.Question == BoothQuestion.Bluff) return _poses.scoff;
            if (_visit.Question == BoothQuestion.Press && !_visit.Speaking) return _poses.startled;
            return _poses.listening;
        }
    }
}
