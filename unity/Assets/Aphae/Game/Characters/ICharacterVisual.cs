using UnityEngine;

namespace Aphae.Game
{
    public enum CharacterPose
    {
        Idle,
        Walk,
        Sit,   // on the couch
        Type,  // seated at a desk, hands on the keyboard
        Sip,   // standing with a cup
        Talk,
        Perch, // on a high stool with a drink, feet on the footrest
        Play,  // on the bench at the piano
        Sing,  // standing at the microphone
        Cabinet,
        Hockey,
        Dance,
    }

    public static class CharacterPoses
    {
        /// <summary>Poses held on a seat: a set gives the place of the hips for these, and of the feet for the others.</summary>
        public static bool IsSeated(this CharacterPose pose) =>
            pose == CharacterPose.Sit || pose == CharacterPose.Type || pose == CharacterPose.Perch || pose == CharacterPose.Play;
    }

    /// <summary>Optional framing span for non-humanoid actors whose hips do not describe their face.</summary>
    public interface ICharacterPortrait
    {
        float PortraitHeight { get; }
    }

    /// <summary>
    /// What the game needs from a character's body, whatever it is made of.
    /// Both primitive and imported actors implement this without changing the sim.
    /// </summary>
    public interface ICharacterVisual
    {
        Transform Root { get; }
        /// <summary>Above the head: where speech bubbles and labels attach.</summary>
        Transform BubbleAnchor { get; }
        /// <summary>Hip height above the root, so a seated character can be put on a seat.</summary>
        float HipHeight { get; }
        void SetPose(CharacterPose pose);
        /// <summary>0 standing still to 1 at full walking speed.</summary>
        void SetLocomotion(float speed01);
        /// <summary>Turn the head toward a point in the world, or straight ahead for null.</summary>
        void LookAt(Vector3? worldPoint);
        /// <summary>True while this character is the one speaking.</summary>
        void SetSpeaking(bool speaking);
        /// <summary>True while this character leans in to say or hear something in private.</summary>
        void SetWhispering(bool whispering);
        /// <summary>Advance the animation. Gait runs on game time; breathing on real time.</summary>
        void Tick(float gameDelta, float realDelta);
    }
}
