using UnityEngine;

namespace Aphae.Game
{
    internal enum Gesture { None, Reach, Bounce, Wave, Flinch, Refuse, Lean, Tug, Tilt, Still }

    public sealed partial class VelvetCharacter
    {
        internal Gesture GestureNow;
        internal float Beat;
        internal Vector3 Face;

        internal void BeginCornerFrame(bool speaking)
        {
            // A corner actor never plays the episode voice clips.
            _voice = null;
            SetSpeaking(speaking);
            GestureNow = Gesture.None;
            // Keep the sine waves in phase over weeks of open time. Idle
            // frequencies use tenths, and the ring rocks at .45 of a stroke.
            _clock = Mathf.Repeat(_clock, 20 * Mathf.PI);
            _phase = Mathf.Repeat(_phase, 2 * Mathf.PI);
            _stroke = Mathf.Repeat(_stroke, 40 * Mathf.PI);
        }

        void CornerPose(ref Vector3 body, ref Vector3 offset, ref Vector3 head, ref float lids)
        {
            if (_pool == PoolAction.Recline)
            {
                // Sit bolt upright when startled, keeping the hip on the bed.
                var hip = Vector3.up * HipHeight;
                body = new Vector3(-8, 0, 0);
                offset = hip - Quaternion.Euler(body) * hip;
                lids = 1;
            }
            float bob = Mathf.Abs(Mathf.Sin(Beat * 5));
            switch (GestureNow)
            {
                case Gesture.Bounce:
                    offset.y += .45f * bob;
                    body.z += 15 * Mathf.Sin(Beat * 5);
                    break;
                case Gesture.Wave:
                    body.z -= 14;
                    head.z += 10;
                    break;
                case Gesture.Flinch:
                    body.x -= 20;
                    lids *= .25f;
                    break;
                case Gesture.Refuse:
                    body.y += 26 * Mathf.Sin(Beat * 8);
                    head.x += 15;
                    break;
                case Gesture.Still:
                    body.x += 8;
                    head.z += 4;
                    lids = 1;
                    break;
                case Gesture.Tilt:
                    head.z += 26;
                    break;
                case Gesture.Lean:
                    body.x += 17;
                    head.z -= 16;
                    lids *= .45f;
                    break;
                case Gesture.Reach:
                    head.x -= 16;
                    body.x += 12 * bob;
                    break;
                case Gesture.Tug:
                    body.x -= 14 + 18 * Mathf.Sin(Beat * 4);
                    head.x += 10;
                    break;
            }
        }

        void CornerHands()
        {
            if (GestureNow == Gesture.Tug)
            {
                var grip = Face - transform.forward * .33f;
                _contacts.HoldBoth(grip + transform.right * .2f, grip - transform.right * .2f, _ease);
                return;
            }
            bool guard = GestureNow is Gesture.Flinch or Gesture.Refuse;
            float width = guard ? .22f : .51f;
            float height = guard ? .76f : .99f + .16f * Mathf.Sin(Beat * 10);
            if (GestureNow == Gesture.Lean) { width = .12f; height = .5f; }
            var right = new Vector3(-width, height, .42f);
            var left = new Vector3(width, GestureNow == Gesture.Wave ? .36f : height, .42f);
            _contacts.HoldBoth(transform.TransformPoint(left), transform.TransformPoint(right), _ease);
        }
    }
}
