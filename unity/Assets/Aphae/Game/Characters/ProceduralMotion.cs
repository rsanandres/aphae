using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Brings a character built from primitives to life with a handful of
    /// sine waves: a walking gait (bob, roll, swinging limbs, a forward
    /// lean), idle breathing, a head that turns to look, and held poses for
    /// sitting, typing, sipping and talking. Every value eases, so nothing
    /// snaps and nothing ever stands frozen.
    /// </summary>
    public sealed class ProceduralMotion
    {
        public struct Rig
        {
            public Transform Body, Head, ArmLeft, ArmRight, LegLeft, LegRight;
            /// <summary>Optional: without them the shoes point the way the legs do.</summary>
            public Transform AnkleLeft, AnkleRight;
        }

        // Tunables (exposed so they can be adjusted live).
        public float StepFrequency = 2.5f;   // steps per second at full speed
        public float BobHeight = 0.035f;
        public float RollDegrees = 3f;
        public float LegSwing = 38f;
        public float ArmSwing = 30f;
        public float LeanDegrees = 7f;
        public float BreatheHeight = 0.008f;
        public float SettleTime = 0.3f;
        public float PoseSharpness = 10f;
        public float HeadTurnLimit = 60f;
        public float PerchLegDegrees = -60f;
        public float WhisperDegrees = 16f;

        readonly Rig _rig;
        readonly Vector3 _bodyRest, _headRest;
        float _phase, _gait, _speed, _breath, _headYaw;
        Vector3? _lookAt;
        bool _speaking;
        CharacterPose _pose;
        // Eased limb angles (pitch about the local X axis; negative swings forward).
        float _armL, _armR, _legL, _legR, _lean, _sink, _reach, _ankle;

        public ProceduralMotion(Rig rig)
        {
            _rig = rig;
            _bodyRest = rig.Body.localPosition;
            _headRest = rig.Head.localEulerAngles;
        }

        public CharacterPose Pose { get => _pose; set => _pose = value; }
        public float Speed { get => _speed; set => _speed = Mathf.Clamp01(value); }
        public Vector3? LookTarget { get => _lookAt; set => _lookAt = value; }
        public bool Speaking { get => _speaking; set => _speaking = value; }
        /// <summary>Leaning in to say or hear something in private. Only on their feet and standing still.</summary>
        public bool Whispering { get; set; }
        /// <summary>How far forward the body leans, in degrees.</summary>
        public float Lean => _lean;
        /// <summary>How much of the walking gait is showing, 0-1.</summary>
        public float Gait => _gait;

        public void Tick(float gameDelta, float realDelta)
        {
            float gaitTarget = _pose == CharacterPose.Walk ? _speed : 0f;
            _gait = Mathf.MoveTowards(_gait, gaitTarget, realDelta / Mathf.Max(SettleTime, 0.01f));
            _phase += gameDelta * StepFrequency * Mathf.PI * _gait;
            _breath += realDelta;

            float swing = Mathf.Sin(_phase);
            float ease = 1f - Mathf.Exp(-PoseSharpness * realDelta);

            // Held pose targets.
            float armL = 0f, armR = 0f, legL = 0f, legR = 0f, lean = 0f, sink = 0f, turn = 0f, reach = 0f, ankle = 0f;
            switch (_pose)
            {
                case CharacterPose.Sit:
                    legL = legR = -82f;
                    armL = armR = -18f;
                    lean = -6f;
                    if (_speaking)
                    {
                        // Talking with the hands: above the waist only, so they stay in the seat.
                        armR = -52f + Mathf.Sin(_breath * 4.2f) * 24f;
                        armL = -34f + Mathf.Sin(_breath * 3.1f + 2f) * 16f;
                        turn = Mathf.Sin(_breath * 1.7f) * 7f;
                    }
                    break;
                case CharacterPose.Type:
                    legL = legR = -82f;
                    // Hands hover over the keyboard, tapping out of step with each other.
                    armL = -62f + Mathf.Sin(_breath * 11f) * 5f;
                    armR = -62f + Mathf.Sin(_breath * 13f + 1.3f) * 5f;
                    lean = 5f;
                    break;
                case CharacterPose.Sip:
                    // The cup comes up to the mouth every few seconds.
                    float lift = Mathf.SmoothStep(0f, 1f, Mathf.Sin(_breath * 1.4f) * 0.5f + 0.5f);
                    armR = -45f - lift * 75f;
                    break;
                case CharacterPose.Perch:
                    // The seat is high, so the legs reach down to a footrest. A sip every now and then.
                    legL = legR = PerchLegDegrees;
                    ankle = -PerchLegDegrees; // flat on the footrest
                    float sip = Mathf.SmoothStep(0f, 1f, Mathf.Sin(_breath * 0.8f) * 2f - 1f);
                    armL = -38f;
                    armR = -45f - sip * 75f;
                    lean = 3f;
                    if (_speaking)
                    {
                        armR = -52f + Mathf.Sin(_breath * 4.2f) * 24f;
                        armL = -34f + Mathf.Sin(_breath * 3.1f + 2f) * 16f;
                        turn = Mathf.Sin(_breath * 1.7f) * 7f;
                    }
                    break;
                case CharacterPose.Play:
                    legL = legR = PerchLegDegrees;
                    ankle = -PerchLegDegrees; // flat on the footrest
                    // Each hand keeps its own time, and the head goes with the tune.
                    armL = -78f + Mathf.Sin(_breath * 5f) * 6f;
                    armR = -77f + Mathf.Sin(_breath * 7.5f + 1.3f) * 7f;
                    lean = 5f + Mathf.Sin(_breath * 2.5f) * 2f;
                    turn = Mathf.Sin(_breath * 1.25f) * 12f;
                    break;
                case CharacterPose.Sing:
                    // One hand up to the microphone, the other for the long notes.
                    armR = -92f;
                    reach = 38f;
                    armL = -30f + Mathf.Sin(_breath * 1.6f) * 28f;
                    lean = -2f + Mathf.Sin(_breath * 0.8f) * 3f;
                    turn = Mathf.Sin(_breath * 0.8f + 1f) * 10f;
                    break;
                case CharacterPose.Talk:
                    if (_speaking)
                    {
                        armR = -30f + Mathf.Sin(_breath * 5f) * 22f;
                        armL = -8f + Mathf.Sin(_breath * 3.4f + 2f) * 8f;
                    }
                    break;
            }

            if (Whispering && (_pose == CharacterPose.Idle || _pose == CharacterPose.Talk))
                lean += WhisperDegrees;

            // The gait rides on top of the pose.
            legL += swing * LegSwing * _gait;
            legR -= swing * LegSwing * _gait;
            armL -= swing * ArmSwing * _gait;
            armR += swing * ArmSwing * _gait;
            lean += LeanDegrees * _gait;

            _armL = Mathf.Lerp(_armL, armL, ease);
            _armR = Mathf.Lerp(_armR, armR, ease);
            _legL = Mathf.Lerp(_legL, legL, ease);
            _legR = Mathf.Lerp(_legR, legR, ease);
            _lean = Mathf.Lerp(_lean, lean, ease);
            _sink = Mathf.Lerp(_sink, sink, ease);
            _reach = Mathf.Lerp(_reach, reach, ease);
            _ankle = Mathf.Lerp(_ankle, ankle, ease);

            _rig.ArmLeft.localRotation = Quaternion.Euler(_armL, 0f, 0f);
            _rig.ArmRight.localRotation = Quaternion.Euler(_armR, -_reach, 0f);
            _rig.LegLeft.localRotation = Quaternion.Euler(_legL, 0f, 0f);
            _rig.LegRight.localRotation = Quaternion.Euler(_legR, 0f, 0f);
            if (_rig.AnkleLeft != null)
                _rig.AnkleLeft.localRotation = Quaternion.Euler(_ankle, 0f, 0f);
            if (_rig.AnkleRight != null)
                _rig.AnkleRight.localRotation = Quaternion.Euler(_ankle, 0f, 0f);

            // Two bobs per stride while walking; a slow breath when still.
            float bob = Mathf.Abs(Mathf.Cos(_phase)) * BobHeight * _gait;
            float breathe = Mathf.Sin(_breath * Mathf.PI) * BreatheHeight * (1f - _gait);
            _rig.Body.localPosition = _bodyRest + new Vector3(0f, bob + breathe - _sink, 0f);
            _rig.Body.localRotation = Quaternion.Euler(_lean, 0f, swing * RollDegrees * _gait);

            // The head turns toward whatever has the character's attention, and nods when speaking.
            float yawTarget = turn;
            if (_lookAt.HasValue)
            {
                Vector3 local = _rig.Body.parent.InverseTransformPoint(_lookAt.Value);
                yawTarget = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -HeadTurnLimit, HeadTurnLimit);
            }
            _headYaw = Mathf.Lerp(_headYaw, yawTarget, 1f - Mathf.Exp(-6f * realDelta));
            float nod = _speaking ? Mathf.Sin(_breath * 6f) * 4f : Mathf.Sin(_breath * 0.9f) * 1.5f;
            _rig.Head.localRotation = Quaternion.Euler(_headRest.x + nod - _lean * 0.6f, _headRest.y + _headYaw, _headRest.z);
        }
    }
}
