using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    public sealed partial class VelvetCharacter
    {
        ArcadeProps _arcade;
        Vector3 _arcadeStation;
        float _time, _step;

        internal void ReadArcade(ArcadeProps arcade, Simulation sim, AgentSim agent, Vector3 at)
        {
            _arcade = arcade;
            if (arcade == null) return;
            arcade.Sample(sim);
            // Arrive before reaching, especially when a view has just been rebuilt.
            if ((transform.position - at).sqrMagnitude > .04f)
                _arcade = null;
            _arcadeStation = at;
            _time = agent.InteractTimer;
        }

        void ArcadePose(ref Vector3 body, ref Vector3 offset, ref Vector3 head, out Vector3 left, out Vector3 right)
        {
            bool ghost = AgentId == "alice", cat = AgentId == "dave", wing = AgentId == "bob";
            float palm = ghost ? .14f : wing ? 0 : .09f;
            float pulse = Mathf.Sin(_time * 7);
            head *= .25f;
            offset = ghost ? Vector3.up * (.08f + .025f * pulse) : Vector3.zero;
            _step = 0;
            if (_pose == CharacterPose.Cabinet)
            {
                _arcade.Controls(_arcadeStation.x, _time, out left, out right);
                left -= Vector3.forward * (palm + .045f);
                right += Vector3.up * (.05f + palm + .09f * Mathf.Max(0, -Mathf.Sin(_time * 12)));
                head.x -= 12;
                body = new Vector3(-3, -5 * pulse, 3 * pulse);
                return;
            }
            if (_pose == CharacterPose.Hockey)
            {
                left = _arcade.Grip(_arcadeStation.x);
                float stroke = (Mathf.Abs(left.x - _arcadeStation.x) - 1.18f) * 6;
                left += Vector3.up * (.10f + palm * .5f) - transform.forward * palm;
                right = _arcadeStation + transform.forward * .8f + transform.right * .38f + Vector3.up * (.85f + palm);
                float aim = Mathf.Clamp((_arcade.Puck.z - _arcadeStation.z) * transform.forward.x * -18, -20, 20);
                head += new Vector3(11, aim, 0);
                body = new Vector3(ghost ? -3 : 2 + stroke * 4, 14 * stroke + aim * .45f, -6 * stroke);
                return;
            }

            // Pip throws both hands up on the backbeat. Peel double-times the step,
            // Dot keeps a small shuffle and Mona twists over the hem of her apron.
            float beat = _time * Mathf.PI * 2;
            _step = Mathf.Sin(beat * (AgentId == "emma" ? 2 : 1));
            float swing = Mathf.Sin(beat), bounce = Mathf.Abs(swing);
            float energy = wing ? .65f : AgentId == "clara" ? 1.2f : 1;
            float tilt = cat ? 4 : 12 * energy;
            body = new Vector3(3 * Mathf.Cos(beat), 21 * swing, -tilt * swing);
            offset += Vector3.up * (ghost ? .14f * bounce : cat ? .02f * bounce : .045f * bounce);
            head += new Vector3(8 * Mathf.Cos(beat * 2), -12 * swing, 8 * swing);
            float lift = AgentId == "clara" ? .29f * bounce : 0;
            Vector3 centre = _arcadeStation + Vector3.up * (.8f + lift) + transform.forward * .25f;
            Vector3 reach = transform.right * (ghost ? .84f : .66f) + Vector3.up * (.47f * energy * swing);
            left = centre - reach;
            right = centre + reach;
        }

        void PlantArcadeFeet()
        {
            // The legs inherit the Body pivot. Undo its sway at the supporting shoe.
            Plant("LegLeft", 1);
            Plant("LegRight", -1);

            void Plant(string name, float side)
            {
                if (!_parts.TryGetValue(name, out var leg)) return;
                float up = Mathf.Max(0, side * _step);
                Vector3 step = new Vector3(side * .045f, .08f, .09f) * up;
                if (AgentId == "bob") step.y -= .048f; // offset of the claws above the rig origin
                leg.Transform.SetPositionAndRotation(transform.TransformPoint(leg.Position + step),
                    transform.rotation * leg.Rotation);
            }
        }
    }
}
