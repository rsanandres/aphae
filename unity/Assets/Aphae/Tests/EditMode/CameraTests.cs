using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class CameraTests
    {
        static ObserverCameraModel NewModel() => new ObserverCameraModel(new Vector2(10f, 6f));

        [Test]
        public void StartsOnTheWholeRoom()
        {
            var model = NewModel();
            model.Snap();
            Assert.AreEqual(ObserverCameraModel.DefaultDistance, model.Distance);
            Assert.AreEqual(ObserverCameraModel.DefaultDistance, Vector3.Distance(model.Position, model.Focus), 0.001f);
            Assert.Less(model.Position.z, 0f, "the camera starts on the near side");
            Assert.Greater(model.Position.y, 10f);
        }

        [Test]
        public void PitchAndZoomStayInsideTheirLimits()
        {
            var model = NewModel();
            model.Orbit(0f, 500f);
            Assert.AreEqual(ObserverCameraModel.MaxPitch, model.TargetPitch);
            model.Orbit(0f, -500f);
            Assert.AreEqual(ObserverCameraModel.MinPitch, model.TargetPitch);

            model.Zoom(100f);
            Assert.AreEqual(ObserverCameraModel.MinDistance, model.TargetDistance);
            model.Zoom(-100f);
            Assert.AreEqual(ObserverCameraModel.MaxDistance, model.TargetDistance);

            model.Orbit(270f, 0f);
            Assert.AreEqual(-90f, model.TargetYaw, 0.001f, "yaw wraps");
        }

        [Test]
        public void PanningFollowsTheCameraHeadingAndStaysNearTheRoom()
        {
            var model = NewModel();
            model.Pan(new Vector2(0.1f, 0f));
            Assert.Greater(model.TargetFocus.x, 0f, "right is +X when looking down the room");
            Assert.AreEqual(0f, model.TargetFocus.z, 0.001f);

            model.Reframe();
            model.Orbit(90f, 0f); // now looking along +X
            model.Pan(new Vector2(0f, 0.1f));
            Assert.Greater(model.TargetFocus.x, 0f, "forward is +X after a quarter turn");

            model.Pan(new Vector2(0f, 100f));
            Assert.AreEqual(10f, model.TargetFocus.x, 0.001f, "the focus cannot leave the room");
        }

        [Test]
        public void TheCameraEasesTowardItsTarget()
        {
            var model = NewModel();
            model.Snap();
            model.Orbit(90f, 0f);
            model.Tick(1f / 60f);
            Assert.Greater(model.Yaw, 0f);
            Assert.Less(model.Yaw, 90f, "it does not jump");
            for (int i = 0; i < 120; i++)
                model.Tick(1f / 60f);
            Assert.AreEqual(90f, model.Yaw, 0.01f, "and it arrives");
        }

        [Test]
        public void FollowingTracksAnAgentUntilThePlayerPans()
        {
            var model = NewModel();
            model.Snap();
            Vector3 agent = new Vector3(3f, 0.6f, -2f);
            model.Follow(() => agent);
            Assert.IsTrue(model.IsFollowing);
            Assert.AreEqual(ObserverCameraModel.FollowDistance, model.TargetDistance);

            agent = new Vector3(5f, 0.6f, 1f);
            for (int i = 0; i < 180; i++)
                model.Tick(1f / 60f);
            Assert.Less(Vector3.Distance(model.Focus, agent), 0.01f);

            model.Pan(new Vector2(0.01f, 0f));
            Assert.IsFalse(model.IsFollowing);
            Assert.AreEqual(ObserverCameraModel.DefaultDistance, model.TargetDistance, "zoom returns to where it was");
        }

        // At about 12 frames a second and below this sent the camera off into the distance.
        [Test]
        public void MovingTheCameraDoesNotDragThePointItLooksAt()
        {
            using var stage = new TestStage();
            var office = stage.BuildOffice(new Simulation(1, spawnCast: false));
            var rig = ObserverCameraRig.Create(stage.Root.transform, stage.Camera, office.Room, stage.Styles);
            Vector3 focus = rig.VirtualCamera.Follow.position;
            rig.transform.position += new Vector3(3f, 2f, 1f);
            Assert.AreEqual(focus, rig.VirtualCamera.Follow.position);
        }

        [Test]
        public void IdleOrbitTurnsAtItsSetRate()
        {
            var model = NewModel();
            model.IdleOrbit = true;
            for (int i = 0; i < 60; i++)
                model.Tick(1f / 60f);
            Assert.AreEqual(model.IdleOrbitSpeed, model.TargetYaw, 0.01f);
        }

        [Test]
        public void WallsBetweenTheCameraAndTheRoomComeDown()
        {
            Vector3 north = Vector3.forward, south = Vector3.back, east = Vector3.right, west = Vector3.left;

            // Eight headings round the room: the wall (or two) the camera is behind is lowered.
            for (int step = 0; step < 8; step++)
            {
                float angle = step * 45f * Mathf.Deg2Rad;
                Vector3 camera = new Vector3(Mathf.Sin(angle), 0.9f, Mathf.Cos(angle)) * 20f;
                int lowered = 0;
                foreach (var wall in new[] { north, south, east, west })
                {
                    bool lower = WallCutaway.ShouldLower(wall, camera, false);
                    Assert.AreEqual(Vector3.Dot(wall, new Vector3(camera.x, 0f, camera.z).normalized) > 0.3f, lower);
                    if (lower) lowered++;
                }
                Assert.AreEqual(step % 2 == 0 ? 1 : 2, lowered, $"heading {step * 45}");
            }

            // Edge-on, a wall keeps whichever state it is already in.
            Vector3 edgeOn = new Vector3(20f, 5f, 4.4f); // facing is about 0.21 for the north wall
            Assert.IsFalse(WallCutaway.ShouldLower(north, edgeOn, false));
            Assert.IsTrue(WallCutaway.ShouldLower(north, edgeOn, true));
            Assert.IsTrue(WallCutaway.ShouldLower(north, new Vector3(0f, 30f, 0f), true), "straight overhead changes nothing");
        }
    }
}
