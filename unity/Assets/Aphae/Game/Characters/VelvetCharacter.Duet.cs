using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    public sealed partial class VelvetCharacter
    {
        bool _harmony, _duet;
        float _songTime;
        public VelvetReaction Reaction { get; private set; }

        internal void ReadDuet(VelvetDuet song, AgentSim agent)
        {
            _harmony = agent.UsingObject?.Id == "harmony";
            _duet = song?.Singing == true && (_harmony || agent.UsingObject?.Id == "microphone");
            _songTime = song?.Beat ?? 0;
            Reaction = song?.Reaction(agent) ?? VelvetReaction.None;
            if (Reaction == VelvetReaction.Clap || _duet) SetMood(VelvetMood.Happy);
            if (Reaction == VelvetReaction.Heckle) SetMood(VelvetMood.Annoyed);
        }

        void DuetPose(ref Vector3 body, ref Vector3 head)
        {
            if (_duet)
            {
                float side = _harmony ? -1 : 1;
                body.z += side * Mathf.Sin(_songTime * 4) * 7;
                head.y += side * 16;
            }
            switch (Reaction)
            {
                case VelvetReaction.Clap:
                    head.x += Mathf.Sin(_songTime * 12) * 7;
                    break;
                case VelvetReaction.Heckle:
                    body.x += 9;
                    head.z += 14;
                    break;
                case VelvetReaction.Refuse:
                    head.y += Mathf.Sin(_songTime * 8) * 26;
                    body.y += Mathf.Sin(_songTime * 8) * 10;
                    break;
            }
        }

        void AudienceHands()
        {
            Vector3 left, right;
            if (Reaction == VelvetReaction.Clap)
            {
                float gap = .054f + .235f * Mathf.Abs(Mathf.Sin(_songTime * 6));
                left = new Vector3(gap, .57f, .39f);
                right = new Vector3(-gap, .57f, .39f);
            }
            else if (Reaction == VelvetReaction.Heckle)
            {
                left = new Vector3(.33f, .98f + .09f * Mathf.Sin(_songTime * 9), .24f);
                // Keep the lower hand clear of Peel's eyes and outside Boo's sheet.
                right = AgentId switch
                {
                    "alice" => new Vector3(-.40f, .59f, .45f),
                    "emma" => new Vector3(-.34f, .59f, .34f),
                    _ => new Vector3(-.18f, .71f, .34f)
                };
            }
            else
            {
                left = new Vector3(.3f, .68f, .39f);
                right = new Vector3(-.3f, .68f, .39f);
            }
            _contacts.HoldBoth(transform.TransformPoint(left), transform.TransformPoint(right), _ease);
        }
    }
}
