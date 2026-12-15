using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>The parts of the confession close-up that need no scene: the caption's timing and the framing.</summary>
    public class CloseUpTests
    {
        const string Opener = "Is this on? Okay. Okay.";
        const string Secret = "I add things to my to-do list after I've done them, just for the tick.";
        const float Frame = 1f / 60f;
        static readonly object Alice = new object(), Bob = new object();

        static float SecondsShown(CaptionQueue captions, string text, float speed)
        {
            float shown = 0f;
            for (int i = 0; i < 60 * 60 && captions.Busy; i++)
            {
                if (captions.Text == text)
                    shown += Frame;
                captions.Tick(Frame, Frame * speed);
            }
            return shown;
        }

        [TestCase(1f)]
        [TestCase(2f)]
        [TestCase(3f)]
        public void EveryLineCanBeReadAtEverySpeed(float speed)
        {
            foreach (string measured in new[] { Opener, Secret })
            {
                var captions = new CaptionQueue();
                captions.Say(Alice, "Alice", Opener, false, 4f);
                // The admission arrives on game time, whether or not the opener has been read.
                float shown = 0f, t = 0f;
                bool said = false;
                for (; (captions.Busy || !said) && t < 60f; t += Frame)
                {
                    if (!said && t * speed >= 4f)
                    {
                        said = true;
                        captions.Say(Alice, "Alice", Secret, true, 8f);
                    }
                    if (captions.Text == measured)
                        shown += Frame;
                    captions.Tick(Frame, Frame * speed);
                }
                Assert.GreaterOrEqual(shown, CaptionQueue.ReadingSeconds(measured) - 0.02f, measured);
                Assert.GreaterOrEqual(shown, (measured == Opener ? 4f : 8f) / speed - 0.05f, "and for as long as it is spoken");
            }
        }

        [Test]
        public void ALongerLineStaysLonger()
        {
            Assert.Greater(CaptionQueue.ReadingSeconds(Secret), CaptionQueue.ReadingSeconds(Opener) + 2f);
        }

        [Test]
        public void ALineStaysWhileTheGameIsPausedAndUntilItIsReadOnceTheyStop()
        {
            var captions = new CaptionQueue();
            captions.Say(Alice, "Alice", Opener, false, 4f);
            for (float t = 0f; t < 20f; t += Frame)
                captions.Tick(Frame, 0f);
            Assert.AreEqual(Opener, captions.Text, "paused, they are still saying it");

            captions.Clear();
            captions.Say(Alice, "Alice", Secret, true, 8f);
            captions.Tick(Frame, Frame);
            captions.StopTalking(Alice);
            Assert.AreEqual(CaptionQueue.ReadingSeconds(Secret), SecondsShown(captions, Secret, 1f), 0.1f);
        }

        [Test]
        public void WhenLinesPileUpOnlyOpenersAreDropped()
        {
            var captions = new CaptionQueue();
            captions.Say(Alice, "Alice", Secret, true, 1f);
            captions.Say(Bob, "Bob", Opener, false, 1f);
            captions.Say(Bob, "Bob", "I have five hoodies.", true, 1f);
            Assert.AreEqual("Alice", captions.Name);
            Assert.Greater(SecondsShown(captions, "I have five hoodies.", 3f), 1.5f);

            captions.Say(Alice, "Alice", Secret, true, 1f);
            captions.Say(Bob, "Bob", Opener, false, 1f);
            captions.Say(Bob, "Bob", "I have five hoodies.", true, 1f);
            Assert.AreEqual(0f, SecondsShown(captions, Opener, 3f), "the unseen opener makes way");
        }

        [TestCase(0f, 1.39f, 1.78f)]
        [TestCase(90f, 1.39f, 1.78f)]
        [TestCase(200f, 0.9f, 1.78f)]
        [TestCase(-45f, 2.5f, 0.6f)]
        public void TheShotLooksThemInTheFaceWhateverTheyFaceAndHoweverBigTheyAre(float yaw, float size, float aspect)
        {
            Vector3 anchor = new Vector3(3f, 2.7f, -1f), forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var shot = new CloseUpShot(anchor, forward, size, aspect);
            Vector3 look = shot.Rotation * Vector3.forward;
            Assert.Less(Vector3.Dot(look, forward), -0.99f, "face on");
            Assert.AreEqual(shot.Position.x + look.x, shot.Position.x - forward.x, 0.01f);

            float half = Mathf.Tan(CloseUpShot.FieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector2 OnScreen(Vector3 world)
            {
                Vector3 local = Quaternion.Inverse(shot.Rotation) * (world - shot.Position);
                Assert.Greater(local.z, 0f);
                return new Vector2(local.x / (local.z * half * aspect), local.y / (local.z * half)); // -1 to 1
            }
            Vector2 face = OnScreen(shot.Face);
            Assert.AreEqual(0f, face.x, 0.01f);
            Assert.That(face.y, Is.InRange(0.05f, 0.4f), "above the middle, clear of the caption");
            Assert.That(OnScreen(anchor).y, Is.InRange(0.5f, 1f), "the top of the head is in the picture");
            Vector3 side = Vector3.Cross(Vector3.up, forward) * (size * 0.3f);
            Assert.Less(Mathf.Abs(OnScreen(shot.Face + side).x), 1f, "and so are both sides of it");
        }

        [Test]
        public void OnlyWhatIsInFrontOfThemIsInTheWay()
        {
            var shot = new CloseUpShot(new Vector3(0f, 2.7f, 0f), Vector3.back, 1.4f, 1.78f);
            var corridor = new Plane[6];
            Bounds box = shot.Corridor(1.78f, corridor);
            bool Blocks(Vector3 centre, Vector3 size) => shot.Blocks(new Bounds(centre, size), corridor, box);

            Vector3 between = Vector3.Lerp(shot.Position, shot.Face, 0.4f);
            Assert.IsTrue(Blocks(between, Vector3.one * 0.3f), "a prop in front of the face");
            Assert.IsTrue(Blocks(Vector3.Lerp(shot.Position, shot.Face, 0.8f), Vector3.one * 0.1f), "close to the face");
            Assert.IsFalse(Blocks(shot.Face + Vector3.forward, new Vector3(3f, 3f, 0.2f)), "the back of the booth");
            Assert.IsFalse(Blocks(shot.Face + Vector3.right * 3f, new Vector3(0.2f, 4f, 3f)), "a side wall");
            Assert.IsFalse(Blocks(new Vector3(0f, -0.1f, 0f), new Vector3(20f, 0.2f, 20f)), "the floor");
            Assert.IsFalse(Blocks(Vector3.up * 2f, Vector3.one * 20f), "the room they are both in");
            Assert.IsFalse(Blocks(shot.Position + Vector3.back * 2f, Vector3.one), "behind the camera");
        }
    }
}
