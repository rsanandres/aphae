using System;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Optional model overrides for characters. An entry maps a key such
    /// as "agent/alice" to a prefab; anyone without an entry is built from
    /// primitives. Furniture is always built from primitives for now:
    /// ObjectView does not consult this.
    /// </summary>
    [CreateAssetMenu(menuName = "Aphae/Visual Library", fileName = "VisualLibrary")]
    public sealed class VisualLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string key;
            public GameObject prefab;
        }

        public Entry[] entries = Array.Empty<Entry>();

        public GameObject Find(string key)
        {
            foreach (var entry in entries)
                if (entry.key == key && entry.prefab != null)
                    return entry.prefab;
            return null;
        }
    }

    /// <summary>
    /// Wraps an imported character prefab. Drives an Animator through three
    /// parameters if it has them: float "Speed", int "Pose" (the
    /// CharacterPose value) and bool "Speaking". A child named
    /// "BubbleAnchor" marks the top of the head.
    /// </summary>
    public sealed class PrefabCharacter : MonoBehaviour, ICharacterVisual
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int PoseId = Animator.StringToHash("Pose");
        static readonly int SpeakingId = Animator.StringToHash("Speaking");

        Animator _animator;
        Transform _anchor;

        public Transform Root => transform;
        public Transform BubbleAnchor => _anchor;
        public float HipHeight => 0.3f;

        public static PrefabCharacter Create(Transform parent, GameObject prefab)
        {
            var instance = Instantiate(prefab, parent, false);
            var character = instance.AddComponent<PrefabCharacter>();
            character._animator = instance.GetComponentInChildren<Animator>();
            character._anchor = instance.transform.Find("BubbleAnchor");
            if (character._anchor == null)
            {
                character._anchor = new GameObject("BubbleAnchor").transform;
                character._anchor.SetParent(instance.transform, false);
                character._anchor.localPosition = new Vector3(0f, 1.18f, 0f);
            }
            return character;
        }

        public void SetPose(CharacterPose pose) { if (_animator != null) _animator.SetInteger(PoseId, (int)pose); }
        public void SetLocomotion(float speed01) { if (_animator != null) _animator.SetFloat(SpeedId, speed01); }
        public void SetSpeaking(bool speaking) { if (_animator != null) _animator.SetBool(SpeakingId, speaking); }
        public void SetWhispering(bool whispering) { }
        public void LookAt(Vector3? worldPoint) { }
        public void Tick(float gameDelta, float realDelta) { if (_animator != null) _animator.speed = realDelta > 0f ? gameDelta / realDelta : 0f; }
    }
}
