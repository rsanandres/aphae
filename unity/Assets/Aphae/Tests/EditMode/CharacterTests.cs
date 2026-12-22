using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class CharacterTests
    {
        TestStage _stage;
        Simulation _sim;
        OfficeView _office;

        [SetUp]
        public void SetUp()
        {
            _stage = new TestStage();
            _stage.Styles.Apply(0);
            _sim = new Simulation(4);
            _sim.Brain = _ => Decision.Idle;
            _sim.EarlySocialHook = false;
            _office = _stage.BuildOffice(_sim);
        }

        [TearDown]
        public void TearDown() => _stage.Dispose();

        AgentView View(int index) =>
            AgentView.Create(_stage.Root.transform, _stage.Styles, _sim, _office, _sim.Agents[index], null);

        [Test]
        public void EachOfTheCastHasTheirOwnColoursAndHair()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (string id in PersonalityProfile.CastIds)
            {
                var look = PrimitiveCharacter.LookFor(id, Color.gray);
                Assert.IsTrue(seen.Add(look.HairStyle), id + " shares a hair style");
                Assert.AreNotEqual(look.Primary, look.Secondary, id);
            }
            Assert.AreEqual(Palette.AlicePrimary, PrimitiveCharacter.LookFor("alice", Color.gray).Primary);
            Assert.AreEqual(Color.gray, PrimitiveCharacter.LookFor("stranger", Color.gray).Primary);
        }

        [Test]
        public void ACharacterIsBuiltWithARigAndStandsAboutOneUnitTall()
        {
            var character = PrimitiveCharacter.Create(_stage.Root.transform, _stage.Styles, "clara", Color.gray);
            Assert.IsNotNull(character.Rig.Body);
            Assert.IsNotNull(character.Rig.Head);
            Assert.IsNotNull(character.Rig.LegLeft);
            Assert.IsNotNull(character.Rig.ArmRight);
            Assert.IsNotNull(character.transform.Find("Body/Head/Bun"), "Clara's bun");

            Bounds bounds = new Bounds(character.transform.position, Vector3.zero);
            foreach (var renderer in character.GetComponentsInChildren<MeshRenderer>())
                bounds.Encapsulate(renderer.bounds);
            Assert.AreEqual(0f, bounds.min.y, 0.03f, "feet on the floor");
            Assert.That(bounds.max.y, Is.InRange(0.95f, 1.22f));
            Assert.Greater(character.BubbleAnchor.position.y, bounds.max.y - 0.05f);
        }

        [Test]
        public void WalkingSwingsTheLimbsAndStoppingSettlesIntoBreathing()
        {
            var character = PrimitiveCharacter.Create(_stage.Root.transform, _stage.Styles, "bob", Color.gray);
            character.SetPose(CharacterPose.Walk);
            character.SetLocomotion(1f);

            // Sample at offsets that do not line up with the 2.5 Hz stride.
            float[] offsets = { 0.5f, 0.7f, 0.6f };
            var legAngles = new float[3];
            var bodyHeights = new float[3];
            for (int s = 0; s < 3; s++)
            {
                for (float t = 0f; t < offsets[s]; t += 1f / 60f)
                    character.Tick(1f / 60f, 1f / 60f);
                legAngles[s] = Mathf.DeltaAngle(0f, character.Rig.LegLeft.localEulerAngles.x);
                bodyHeights[s] = character.Rig.Body.localPosition.y;
            }
            Assert.AreNotEqual(legAngles[0], legAngles[1]);
            Assert.AreNotEqual(legAngles[1], legAngles[2]);
            Assert.AreNotEqual(bodyHeights[0], bodyHeights[1]);
            float leftArm = Mathf.DeltaAngle(0f, character.Rig.ArmLeft.localEulerAngles.x);
            float leftLeg = Mathf.DeltaAngle(0f, character.Rig.LegLeft.localEulerAngles.x);
            Assert.Less(leftArm * leftLeg, 0f, "an arm swings against the leg on its side");

            // Stop: the gait fades out within the settle time, but the body keeps breathing.
            character.SetPose(CharacterPose.Idle);
            character.SetLocomotion(0f);
            for (float t = 0f; t < 0.6f; t += 1f / 60f)
                character.Tick(1f / 60f, 1f / 60f);
            Assert.AreEqual(0f, character.Motion.Gait, 0.001f);
            float first = character.Rig.Body.localPosition.y;
            for (float t = 0f; t < 0.5f; t += 1f / 60f)
                character.Tick(1f / 60f, 1f / 60f);
            Assert.AreNotEqual(first, character.Rig.Body.localPosition.y, "never frozen");
        }

        [Test]
        public void PosesBendTheRightLimbs()
        {
            var character = PrimitiveCharacter.Create(_stage.Root.transform, _stage.Styles, "alice", Color.gray);
            void Settle(CharacterPose pose)
            {
                character.SetPose(pose);
                for (float t = 0f; t < 1f; t += 1f / 60f)
                    character.Tick(1f / 60f, 1f / 60f);
            }
            float Angle(Transform limb) => Mathf.DeltaAngle(0f, limb.localEulerAngles.x);

            Settle(CharacterPose.Sit);
            Assert.Less(Angle(character.Rig.LegLeft), -70f, "seated: thighs forward");
            Settle(CharacterPose.Type);
            Assert.Less(Angle(character.Rig.ArmLeft), -45f, "typing: hands up at the keyboard");
            Assert.Less(Angle(character.Rig.LegRight), -70f);
            Settle(CharacterPose.Idle);
            Assert.AreEqual(0f, Angle(character.Rig.LegLeft), 1f, "standing again");
        }

        [Test]
        public void SeatedAndSpeakingMovesArmsAndHeadButNotTheSeat()
        {
            var character = PrimitiveCharacter.Create(_stage.Root.transform, _stage.Styles, "dave", Color.gray);
            var rig = character.Rig;
            // How far each part swings over three seconds, after it has settled.
            (float arm, float head, float leg, float body) Swing(bool speaking)
            {
                character.SetPose(CharacterPose.Sit);
                character.SetSpeaking(speaking);
                for (int i = 0; i < 90; i++)
                    character.Tick(1f / 60f, 1f / 60f);
                Quaternion arm = rig.ArmRight.localRotation, head = rig.Head.localRotation, leg = rig.LegLeft.localRotation, body = rig.Body.localRotation;
                float a = 0f, h = 0f, l = 0f, b = 0f;
                for (int i = 0; i < 180; i++)
                {
                    character.Tick(1f / 60f, 1f / 60f);
                    a = Mathf.Max(a, Quaternion.Angle(arm, rig.ArmRight.localRotation));
                    h = Mathf.Max(h, Quaternion.Angle(head, rig.Head.localRotation));
                    l = Mathf.Max(l, Quaternion.Angle(leg, rig.LegLeft.localRotation));
                    b = Mathf.Max(b, Quaternion.Angle(body, rig.Body.localRotation));
                }
                return (a, h, l, b);
            }

            var talking = Swing(true);
            Assert.Greater(talking.arm, 20f, "talking with the hands");
            Assert.Greater(talking.head, 5f);
            Assert.Less(talking.leg, 0.5f, "the legs stay where they are");
            Assert.Less(talking.body, 0.5f, "and so do the hips");
            Assert.AreEqual(-82f, Mathf.DeltaAngle(0f, rig.LegRight.localEulerAngles.x), 1f, "still seated");

            var silent = Swing(false);
            Assert.Less(silent.arm, 0.5f, "the hands rest when the line ends");
            Assert.Less(silent.leg, 0.5f);
        }

        [Test]
        public void ACornerWalkerTakesShorterStepsDuringTheHold()
        {
            var room = new CornerRhythm(_sim);
            room.Time.last = CornerMoment.Volley;
            room.Time.age = 0;
            _sim.Agents[0].Execute(Decision.GoTo(_sim.Office.Objects[2]));
            var view = View(0);
            var leg = ((PrimitiveCharacter)view.Visual).Rig.LegLeft;
            float Swing(float rate)
            {
                float angle = 0;
                for (int i = 0; i < 12; i++)
                {
                    view.Step(1f / 12, rate);
                    angle = Mathf.Max(angle, Mathf.Abs(Mathf.DeltaAngle(0, leg.localEulerAngles.x)));
                }
                return angle;
            }
            room.Tick(1f / 12, false);
            Assert.That(Swing(room.WalkRate), Is.InRange(.1f, 10f));
            Assert.Greater(Swing(1), 20f);
        }

        [Test]
        public void AViewStandsWhereItsAgentIsAndSitsAtTheDeskItUses()
        {
            var view = View(0);
            var alice = _sim.Agents[0];
            Assert.AreEqual(WorldSpace.ToUnity(alice.Position), view.transform.position);
            Assert.IsNotNull(view.GetComponent<CapsuleCollider>());
            Assert.IsTrue(view.GetComponent<Rigidbody>().isKinematic);

            var desk = _sim.Office.Objects[0];
            alice.Position = desk.UsePoint;
            alice.Execute(Decision.GoTo(desk));
            _sim.Tick(0.1f);
            Assert.AreEqual(AgentState.Interacting, alice.State);
            view.Snap();

            var anchor = _office.ViewOf(desk).UseAnchor;
            Assert.AreEqual(anchor.position.x, view.transform.position.x, 0.001f);
            Assert.AreEqual(anchor.position.y - view.Visual.HipHeight, view.transform.position.y, 0.001f, "hips on the seat");
            Assert.Greater(Vector3.Dot(view.transform.forward, Vector3.forward), 0.99f, "facing the monitor");
        }

        [Test]
        public void TheInspectorDescribesWhatAnAgentIsDoing()
        {
            var alice = _sim.Agents[0];
            Assert.AreEqual("Idle", AgentInspector.Describe(alice));
            alice.Execute(Decision.GoTo(_sim.Office.Objects[2]));
            Assert.AreEqual("Heading to the coffee machine", AgentInspector.Describe(alice));
            alice.Execute(Decision.TalkTo(_sim.Agents[1]));
            Assert.AreEqual("Going to talk to Dot", AgentInspector.Describe(alice));

            var needs = new Needs();
            Assert.AreEqual("", WorldLabels.MoodGlyph(needs));
            needs.Set(NeedType.Productivity, 10f);
            Assert.AreEqual("!!", WorldLabels.MoodGlyph(needs));
            needs.Set(NeedType.Energy, 10f);
            Assert.AreEqual("zzZ", WorldLabels.MoodGlyph(needs), "exhaustion shows first");
        }
    }
}
