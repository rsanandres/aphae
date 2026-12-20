using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    public sealed partial class VelvetCharacter
    {
        enum PoolAction { None, Recline, Float, Paddle, Climb, Dip }
        PoolAction _pool;
        float _stroke, _splashTime;
        bool _throwing, _funny;
        Vector3 _otherRing;

        // Measured at the centre of the rails in the presented (mirrored) Pool.
        const float LadderX = -4.12f;
        internal static bool OnLadder(AgentSim agent, Vector3 position) =>
            agent.OffTheFloor && !agent.InTheWater && Mathf.Abs(position.x - LadderX) < .25f && position.z > -4.65f;

        // Presentation only. On the way out TargetObject may already be something on deck.
        internal void ReadPool(AgentSim agent, bool here, Vector3 position)
        {
            _pool = !here ? PoolAction.None : agent.UsingObject?.Id switch
            {
                "lounger_left" or "lounger_right" => PoolAction.Recline,
                "ring_back" or "ring_front" => PoolAction.Float,
                "edge_back" or "edge_front" => PoolAction.Dip,
                _ when agent.InTheWater => PoolAction.Paddle,
                _ when OnLadder(agent, position) => PoolAction.Climb,
                _ => PoolAction.None
            };
            if (_pool != PoolAction.Float) _splashTime = 0;
        }

        /// <summary>Start a throw or recoil towards the other swimmer.</summary>
        public void Splash(Vector3 other, bool throwing, bool funny)
        {
            _otherRing = other;
            _throwing = throwing;
            _funny = funny;
            _splashTime = 1;
        }

        // All contact distances below are in Pool world units, relative to the station.
        // Rotate the rigid torso about the exported hip instead of the floor origin.
        void PoolPose(float delta, float breath, ref Vector3 body, ref Vector3 offset, ref Vector3 head,
            out Vector3 leftHand, out Vector3 rightHand, out float blink, out float shield)
        {
            _stroke += delta * (AgentId switch { "emma" => 8f, "bob" => 4f, "alice" => 3f, _ => 6f });
            float wave = Mathf.Sin(_stroke), rise = Mathf.Cos(_stroke);
            float scale = transform.lossyScale.y;
            Vector3 hip = Vector3.up * HipHeight;
            Vector3 at = transform.TransformPoint(hip);
            Vector3 Point(float side, float height, float ahead) =>
                at + transform.right * side + Vector3.up * (height - at.y) + transform.forward * ahead;
            bool ghost = AgentId == "alice", peel = AgentId == "emma";
            float footL = 0, footR = 0;
            Vector3 stepL = default, stepR = default;
            Vector3 shift = default;
            blink = 1;
            shield = 0;
            head *= .25f;
            switch (_pool)
            {
                case PoolAction.Recline:
                    // Cushion top .897, pillow top 1.23. Dot's hat, Mona's ears and Boo's
                    // continuous sheet need different clearances at the same pillow.
                    float support = AgentId switch
                    {
                        "alice" => 1.55f, "bob" => 1.17f, "clara" => 1.21f, "emma" => 1.27f, _ => 1.24f
                    };
                    body = new Vector3(-65, 0, 0);
                    shift = new Vector3(0, support - .98f + .006f * breath, .26f);
                    head = ghost || peel ? Vector3.zero : new Vector3(10, 4 * breath, -3);
                    footL = 16 + 4 * breath;
                    footR = 10;
                    float spread = ghost ? .86f : .55f;
                    leftHand = Point(-spread, support + .12f, -.36f);
                    rightHand = Point(spread, support - .04f, -.04f);
                    if (!_speaking) blink = .25f;
                    break;
                case PoolAction.Float:
                    float rock = Mathf.Sin(_stroke * .45f);
                    body = new Vector3(ghost ? -5 : -13 + 3 * breath, 5 * rock, 4 * rock);
                    shift.y = .035f * breath - (ghost ? 0 : .09f);
                    footL = -17 + 13 * wave;
                    footR = -17 - 13 * wave;
                    leftHand = Point(-.88f, 1.41f, .26f + .08f * rock);
                    rightHand = Point(.88f, 1.41f, .26f - .08f * rock);
                    if (_splashTime > 0)
                    {
                        // Scoop beside the tube, turn through the throw. The other
                        // swimmer shields their eyes a beat later, then peeks out.
                        float t = 1 - _splashTime;
                        _splashTime = Mathf.Max(0, _splashTime - delta);
                        float Beat(float start, float end) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));
                        Vector3 toward = Vector3.ProjectOnPlane(_otherRing - at, Vector3.up).normalized;
                        float side = Mathf.Sign(Vector3.Dot(toward, transform.right));
                        float turn = Vector3.SignedAngle(transform.forward, toward, Vector3.up);
                        if (_throwing)
                        {
                            float swing = Beat(.04f, .24f), weight = Beat(0, .09f) * (1 - Beat(.31f, .72f));
                            body = Vector3.Lerp(body, new Vector3(13, turn * .67f, -side * 13), weight);
                            Vector3 arc = Point(side * .78f, 1.22f + .87f * swing, .3f) +
                                (toward * 1.02f - transform.right * side * .51f) * swing;
                            if (side > 0) rightHand = Vector3.Lerp(rightHand, arc, weight);
                            else leftHand = Vector3.Lerp(leftHand, arc, weight);
                        }
                        else
                        {
                            float flinch = Beat(.09f, .25f) * (1 - Beat(.44f, .96f));
                            body = Vector3.Lerp(body, new Vector3(ghost ? -12 : -25, turn * .35f, side * 14), flinch);
                            head.z += (_funny ? 12 : -9) * side * flinch;
                            blink = 1 - .92f * flinch;
                            if (AgentId == "clara" || peel)
                                shield = flinch;
                            else
                            {
                                float guard = ghost ? .68f : .39f;
                                leftHand = Vector3.Lerp(leftHand, Point(-guard, 1.85f, guard), flinch);
                                rightHand = Vector3.Lerp(rightHand, Point(guard, 1.95f, guard), flinch);
                            }
                        }
                    }
                    break;
                case PoolAction.Paddle:
                    // Alternating recovery above the surface and pull below it.
                    body = new Vector3(ghost || peel ? 8 : 16, 8 * wave, 7 * rise);
                    head.x -= ghost || peel ? 0 : 19;
                    shift.y = (peel ? .54f : ghost ? .42f : .34f) + .04f * rise;
                    leftHand = Point(-.63f, 1.03f + .26f * rise, .24f + .39f * wave);
                    rightHand = Point(.63f, 1.03f - .26f * rise, .24f - .39f * wave);
                    footL = 22 + 18 * rise;
                    footR = 22 - 18 * rise;
                    break;
                case PoolAction.Climb:
                    // Rungs at .34, .71 and 1.08. The stroke follows height in
                    // either direction and stops when the simulation pauses.
                    float y = transform.position.y;
                    float step = Mathf.Sin(y * Mathf.PI / .37f);
                    body = new Vector3(10, 0, 6 * step);
                    shift.z = -(ghost ? .31f : .12f) * Mathf.Clamp01((1.12f - y) * 3);
                    float rail = Mathf.Clamp(transform.position.z + .38f, -4.04f, -3.22f);
                    Vector3 Grip(float sign) => new Vector3(LadderX + sign * .66f,
                        Mathf.Min(1.64f, y + .86f + sign * .18f * step), rail);
                    leftHand = Grip(-1);
                    rightHand = Grip(1);
                    float reach = Mathf.Clamp01((-3.82f - transform.position.z) * 4);
                    stepL = new Vector3(0, .16f * step, .24f) * reach;
                    stepR = new Vector3(0, -.16f * step, .24f) * reach;
                    break;
                case PoolAction.Dip: // Pool edge. Keep the shoes with the legs, clear of the coping.
                    body = new Vector3(-6 + 3 * breath, 0, 3 * wave);
                    head.x += ghost || peel ? 0 : 12;
                    shift = new Vector3(0, -.035f, .15f);
                    // Pip has shins. Dot and Peel have only footwear, with the
                    // pivot at the heel, so tip the toes down to reach the water.
                    if (AgentId == "clara")
                    {
                        footL = -18 + 16 * wave;
                        footR = -18 - 16 * wave;
                        stepL = stepR = Vector3.forward * .05f;
                    }
                    else if (peel || AgentId == "bob")
                    {
                        shift.z = .21f;
                        footL = 29 + 14 * wave;
                        footR = 29 - 14 * wave;
                        stepL = stepR = new Vector3(0, peel ? -.036f : -.085f, .06f);
                    }
                    leftHand = Point(ghost ? -.82f : -.52f, 1.16f, -.05f);
                    rightHand = Point(ghost ? .82f : .52f, 1.16f, -.05f);
                    break;
                default:
                    throw new System.InvalidOperationException("Unknown Pool action");
            }
            offset = hip - Quaternion.Euler(body) * hip + shift / scale;
            Move("LegLeft", Vector3.right * footL, stepL / scale);
            Move("LegRight", Vector3.right * footR, stepR / scale);
        }
    }
}
