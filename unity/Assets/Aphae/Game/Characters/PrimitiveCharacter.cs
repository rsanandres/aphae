using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// A chibi office worker assembled from styled primitives, following
    /// the proportions of the Godot sprite: a big head, a small tapered
    /// body, stubby limbs. Hair shape and colours come from the cast entry,
    /// so each person reads by silhouette alone.
    /// </summary>
    public sealed class PrimitiveCharacter : MonoBehaviour, ICharacterVisual
    {
        public const float Hip = 0.3f;

        ProceduralMotion _motion;

        public Transform Root => transform;
        public Transform BubbleAnchor { get; private set; }
        public float HipHeight => Hip;
        public ProceduralMotion Motion => _motion;
        /// <summary>The limb and body transforms, for checks and tuning.</summary>
        public ProceduralMotion.Rig Rig { get; private set; }

        /// <summary>The colours and hair one of the cast wears.</summary>
        public readonly struct Look
        {
            public readonly Color Primary, Secondary, Hair, Skin;
            public readonly string HairStyle;

            public Look(Color primary, Color secondary, Color hair, string hairStyle)
            {
                Primary = primary;
                Secondary = secondary;
                Hair = hair;
                Skin = Palette.WoodLight;
                HairStyle = hairStyle;
            }
        }

        public static Look LookFor(string id, Color fallback)
        {
            switch (id)
            {
                case "alice": return new Look(Palette.AlicePrimary, Palette.AliceSecondary, Palette.AliceHair, "bob");
                case "bob": return new Look(Palette.BobPrimary, Palette.BobSecondary, Palette.BobHair, "messy");
                case "clara": return new Look(Palette.ClaraPrimary, Palette.ClaraSecondary, Palette.ClaraHair, "bun");
                case "dave": return new Look(Palette.DavePrimary, Palette.DaveSecondary, Palette.DaveHair, "flat");
                case "emma": return new Look(Palette.EmmaPrimary, Palette.EmmaSecondary, Palette.EmmaHair, "tails");
                default: return new Look(fallback, Palette.Darkened(fallback, 0.3f), Palette.WoodDark, "messy");
            }
        }

        public static PrimitiveCharacter Create(Transform parent, StyleManager styles, string id, Color fallbackColor)
        {
            var go = new GameObject("Body " + id);
            go.transform.SetParent(parent, false);
            var character = go.AddComponent<PrimitiveCharacter>();
            character.BuildBody(styles, LookFor(id, fallbackColor));
            return character;
        }

        void BuildBody(StyleManager s, Look look)
        {
            var t = transform;
            Color pants = Palette.Darkened(look.Secondary, 0.15f);

            // Legs hang from hip pivots so they can swing.
            var legL = Build.Group("Leg Left", t, new Vector3(-0.09f, Hip, 0f));
            var legR = Build.Group("Leg Right", t, new Vector3(0.09f, Hip, 0f));
            foreach (var leg in new[] { legL, legR })
            {
                Build.Capsule(s, leg, "Leg", 0.07f, 0.3f, new Vector3(0f, -0.14f, 0f), pants);
                var ankle = Build.Group("Ankle", leg, new Vector3(0f, -0.23f, 0f));
                Build.Box(s, ankle, "Shoe", new Vector3(0.13f, 0.07f, 0.19f), new Vector3(0f, -0.035f, 0.03f), Palette.Outline);
            }

            // Everything above the hips rides on the body, which bobs and leans.
            var body = Build.Group("Body", t, new Vector3(0f, Hip, 0f));
            Build.Cylinder(s, body, "Torso", 0.17f, 0.32f, new Vector3(0f, 0.16f, 0f), look.Primary, topRadius: 0.13f);
            Build.Cylinder(s, body, "Belt", 0.175f, 0.06f, new Vector3(0f, 0.03f, 0f), look.Secondary);

            var armL = Build.Group("Arm Left", body, new Vector3(-0.2f, 0.27f, 0f));
            var armR = Build.Group("Arm Right", body, new Vector3(0.2f, 0.27f, 0f));
            foreach (var arm in new[] { armL, armR })
            {
                Build.Capsule(s, arm, "Arm", 0.05f, 0.26f, new Vector3(0f, -0.11f, 0f), look.Primary);
                Build.Sphere(s, arm, "Hand", Vector3.one * 0.055f, new Vector3(0f, -0.25f, 0f), look.Skin);
            }

            var head = Build.Group("Head", body, new Vector3(0f, 0.33f, 0f));
            Build.Sphere(s, head, "Face", new Vector3(0.24f, 0.22f, 0.23f), new Vector3(0f, 0.2f, 0f), look.Skin);
            foreach (float x in new[] { -0.085f, 0.085f })
                Build.Sphere(s, head, "Eye", Vector3.one * 0.032f, new Vector3(x, 0.2f, 0.205f), Palette.Outline, shadows: false);
            BuildHair(s, head, look);

            BubbleAnchor = Build.Group("Bubble Anchor", t, new Vector3(0f, 1.26f, 0f));
            Rig = new ProceduralMotion.Rig { Body = body, Head = head, ArmLeft = armL, ArmRight = armR, LegLeft = legL, LegRight = legR, AnkleLeft = legL.Find("Ankle"), AnkleRight = legR.Find("Ankle") };
            _motion = new ProceduralMotion(Rig);
        }

        static void BuildHair(StyleManager s, Transform head, Look look)
        {
            // A cap over the top and back of the head for everyone...
            Build.Sphere(s, head, "Hair", new Vector3(0.255f, 0.17f, 0.25f), new Vector3(0f, 0.3f, -0.025f), look.Hair);
            Build.Sphere(s, head, "Hair Back", new Vector3(0.24f, 0.2f, 0.16f), new Vector3(0f, 0.22f, -0.11f), look.Hair);
            // ...then the shape that makes the silhouette theirs.
            switch (look.HairStyle)
            {
                case "bob":
                    foreach (float x in new[] { -0.21f, 0.21f })
                        Build.Sphere(s, head, "Hair Side", new Vector3(0.09f, 0.19f, 0.15f), new Vector3(x, 0.15f, -0.02f), look.Hair);
                    break;
                case "bun":
                    Build.Sphere(s, head, "Bun", Vector3.one * 0.12f, new Vector3(0f, 0.44f, -0.13f), look.Hair);
                    break;
                case "tails":
                    foreach (float x in new[] { -0.27f, 0.27f })
                        Build.Sphere(s, head, "Tail", new Vector3(0.08f, 0.15f, 0.08f), new Vector3(x, 0.14f, -0.08f), look.Hair);
                    break;
                case "flat":
                    Build.Box(s, head, "Flat Top", new Vector3(0.38f, 0.09f, 0.36f), new Vector3(0f, 0.43f, -0.02f), look.Hair);
                    break;
                default: // messy
                    Build.Sphere(s, head, "Tuft", Vector3.one * 0.09f, new Vector3(-0.1f, 0.44f, 0.04f), look.Hair);
                    Build.Sphere(s, head, "Tuft", Vector3.one * 0.08f, new Vector3(0.09f, 0.46f, -0.03f), look.Hair);
                    Build.Sphere(s, head, "Tuft", Vector3.one * 0.07f, new Vector3(0.01f, 0.43f, 0.13f), look.Hair);
                    break;
            }
        }

        public void SetPose(CharacterPose pose) => _motion.Pose = pose;
        public void SetLocomotion(float speed01) => _motion.Speed = speed01;
        public void LookAt(Vector3? worldPoint) => _motion.LookTarget = worldPoint;
        public void SetSpeaking(bool speaking) => _motion.Speaking = speaking;
        public void SetWhispering(bool whispering) => _motion.Whispering = whispering;
        public void Tick(float gameDelta, float realDelta) => _motion.Tick(gameDelta, realDelta);
    }
}
