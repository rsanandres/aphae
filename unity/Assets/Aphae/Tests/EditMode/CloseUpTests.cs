using Aphae.Core;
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

        [Test]
        public void TakingSomeonesLinesAwayLeavesTheNextPersonsTheirWholeTime()
        {
            var captions = new CaptionQueue();
            captions.Say(Alice, "Alice", Opener, false, 4f);
            captions.Say(Alice, "Alice", Secret, true, 8f);
            captions.Say(Bob, "Bob", "I have five hoodies.", true, 0f);
            captions.Tick(1f, 1f);
            captions.Drop(Alice);
            Assert.IsFalse(captions.Has(Alice));
            Assert.AreSame(Bob, captions.Owner);
            Assert.AreEqual(CaptionQueue.ReadingSeconds("I have five hoodies."), SecondsShown(captions, "I have five hoodies.", 1f), 0.05f);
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

        // --- The private area is as big as it has to be ---

        const float WidestHead = 0.35f, TallestHair = 1.2f; // in the characters' own units (PrimitiveCharacter)

        [Test]
        public void NobodyOutsideThePrivateAreaReachesIntoTheCloseUp([Values(1f, 1.45f, 2f)] float castScale)
        {
            float pixels = castScale * Config.TileSize;
            var area = new PrivateArea(Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 12f), pixels);
            // Hip to anchor is 0.96 of a unit. Sim y runs towards the camera here, which is world -Z.
            var shot = new CloseUpShot(new Vector3(0f, 1.26f * castScale, 0f), Vector3.back, 0.96f * castScale, 16f / 9f);
            float slope = Mathf.Tan(CloseUpShot.FieldOfView * 0.5f * Mathf.Deg2Rad) * 16f / 9f;
            int outside = 0;
            for (float ahead = 0f; ahead <= 200f; ahead += 1f)
                for (float aside = -120f; aside <= 120f; aside += 1f)
                {
                    if (area.Contains(new Vector2(aside, ahead)))
                        continue;
                    outside++;
                    Vector3 person = new Vector3(aside, 0f, -ahead) / Config.TileSize;
                    Vector3 seen = Quaternion.Inverse(shot.Rotation) * (person - shot.Position);
                    float head = WidestHead * castScale;
                    bool inPicture = seen.z + head > CloseUpShot.NearClip && Mathf.Abs(seen.x) - seen.z * slope < head * Mathf.Sqrt(1f + slope * slope);
                    Assert.IsFalse(inPicture, $"someone {ahead} px in front and {aside} px to the side is in it");
                }
            Assert.Greater(outside, 1000);
        }

        [TestCase(26f)]
        [TestCase(13f)]
        [TestCase(6f)]
        public void FromTheStudioCameraNobodyOutsideItStandsInFrontOfTheOpening(float distance)
        {
            var set = PlayableSetDefinition.Load("studio");
            var booth = System.Array.Find(set.stations, s => s.kind == OfficeObject.ConfessionBooth);
            var pod = System.Array.Find(set.floorZones, zone => zone.name == "pod");
            var area = new PrivateArea(set.WorldXZToSim(booth.useWorldX, booth.useWorldZ), new Vector2(booth.facingX, -booth.facingZ),
                set.CellToSim(booth.approachCol, booth.approachRow), set.primitiveCharacterScale * set.grid.pixelsPerUnit);
            float openingZ = set.SimToWorldXZ(set.CellToSim(booth.approachCol, pod.maxRow)).y;
            // The wide view, or the same angle zoomed in on the booth.
            var view = new ObserverCameraModel(new Vector2(12f, 12f))
            {
                TargetPitch = set.camera.defaultPitch, TargetDistance = distance,
                TargetFocus = new Vector3(0f, set.camera.focusY, distance > 20f ? set.camera.focusZ : booth.useWorldZ),
            };
            view.Snap();
            for (int row = pod.maxRow + 1; row < set.grid.rows; row++)
            {
                Vector2 spot = set.CellToSim(booth.approachCol, row);
                if (area.Contains(spot))
                    continue;
                float z = set.SimToWorldXZ(spot).y;
                if (z <= view.Position.z)
                    break; // behind the camera
                float sight = Mathf.Lerp(pod.elevation, view.Position.y, (openingZ - z) / (openingZ - view.Position.z));
                Assert.Greater(sight, TallestHair * set.primitiveCharacterScale, $"someone in row {row} hides the bottom of the opening");
            }
        }
    }
}
