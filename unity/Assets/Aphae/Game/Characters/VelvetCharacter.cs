using System;
using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    public enum VelvetMood { Happy, Annoyed, Sad, Nervous, Smug }

    /// <summary>Five rigid-part performers. All geometry is from the editable Velvet originals.
    /// Each actor has independent pivots; there is no Animator or shared skeleton.</summary>
    public sealed class VelvetCharacter : MonoBehaviour, ICharacterVisual, ICharacterPortrait
    {
        struct Part
        {
            public Transform Transform;
            public Vector3 Position, Scale;
            public Quaternion Rotation;
            public Part(Transform t) { Transform = t; Position = t.localPosition; Rotation = t.localRotation; Scale = t.localScale; }
        }
        readonly Dictionary<string, Part> _parts = new Dictionary<string, Part>();
        Transform _anchor;
        float _hipHeight;
        VelvetContacts _contacts;
        CharacterPose _pose;
        Vector3? _look;
        float _clock, _phase, _speed, _gait, _yaw, _speechClock, _ease = 1;
        bool _speaking;
        AudioSource _voice;
        AudioClip _clip;
        AudioDirector _audio;
        public string AgentId { get; private set; }
        public VelvetMood Mood { get; private set; }
        public Transform Root => transform;
        public Transform BubbleAnchor => _anchor;
        public float PortraitHeight => .88f * Mathf.Abs(transform.lossyScale.y);
        public float HipHeight => _hipHeight;
        public CharacterPose Pose => _pose;
        public bool Speaking => _speaking;
        public Vector3 LeftHandPoint => _contacts.LeftPoint;
        public Vector3 RightHandPoint => _contacts.RightPoint;
        public static string ModelFor(string id) => id switch
        {
            "clara" => "Pip", "dave" => "Mona", "bob" => "Dot", "emma" => "Peel", "alice" => "Boo", _ => null
        };
        public static string DisplayName(AgentSim agent) => ModelFor(agent.Id) is string name ? name + " (" + agent.Name + ")" : agent.Name;
        public static VelvetCharacter Create(Transform parent, GameObject prefab, string id)
        {
            var go = Instantiate(prefab, parent, false);
            var actor = go.AddComponent<VelvetCharacter>();
            actor.AgentId = id;
            foreach (var t in go.GetComponentsInChildren<Transform>())
                if (!actor._parts.ContainsKey(t.name)) actor._parts.Add(t.name, new Part(t));
            actor._hipHeight = go.transform.InverseTransformPoint(actor._parts["HipAnchor"].Transform.position).y;
            actor._anchor = actor._parts["BubbleAnchor"].Transform;
            // Keep label layout stable while the body breathes, hops and floats below it.
            actor._anchor.SetParent(go.transform, false);
            actor._anchor.localPosition = new Vector3(0, 1.35f, 0);
            actor._contacts = new VelvetContacts(go.transform, id);
            actor._voice = go.AddComponent<AudioSource>();
            actor._voice.playOnAwake = false;
            actor._voice.spatialBlend = 0f;
            actor._clip = VelvetVoice.Create(id);
            actor._audio = FindFirstObjectByType<AudioDirector>();
            actor.SetMood(id == "dave" ? VelvetMood.Annoyed : id == "emma" ? VelvetMood.Nervous : id == "bob" ? VelvetMood.Smug : VelvetMood.Happy);
            return actor;
        }
        public void SetMood(VelvetMood mood) => Mood = mood;
        public void ReadMood(AgentSim agent)
        {
            // Read-only reactions preserve the simulation as the sole state owner.
            float affinity = agent.TalkingTo != null && agent.Relationships.All.TryGetValue(agent.TalkingTo.Name, out var relation) ? relation.Affinity : 0;
            if (agent.Needs.Get(NeedType.Energy) < 25 || agent.Needs.Get(NeedType.Social) < 25) SetMood(VelvetMood.Sad);
            else if (agent.Needs.Get(NeedType.Hunger) < 30) SetMood(VelvetMood.Annoyed);
            else if (agent.Needs.Get(NeedType.Productivity) < 30) SetMood(VelvetMood.Nervous);
            else if (agent.TalkingTo != null && affinity < -10) SetMood(VelvetMood.Annoyed);
            else if (agent.TalkingTo != null && affinity > 15) SetMood(VelvetMood.Happy);
            else if (agent.Needs.Get(NeedType.Productivity) > 90) SetMood(VelvetMood.Smug);
            else if (AgentId == "dave") SetMood(VelvetMood.Annoyed);
            else if (AgentId == "emma") SetMood(VelvetMood.Nervous);
            else if (AgentId == "bob" || AgentId == "alice") SetMood(VelvetMood.Smug);
            else SetMood(VelvetMood.Happy);
        }
        public void SetPose(CharacterPose pose) => _pose = pose;
        public void SetLocomotion(float speed01) => _speed = Mathf.Clamp01(speed01);
        public void LookAt(Vector3? worldPoint) => _look = worldPoint;
        public void SetSpeaking(bool speaking)
        {
            if (speaking && !_speaking) _speechClock = 0;
            _speaking = speaking;
            if (!speaking && _voice != null) _voice.Stop();
        }
        void Move(string name, Vector3 angles, Vector3 offset = default, Vector3 scale = default)
        {
            if (!_parts.TryGetValue(name, out var p)) return;
            p.Transform.localRotation = Quaternion.Slerp(p.Transform.localRotation, p.Rotation * Quaternion.Euler(angles), _ease);
            p.Transform.localPosition = Vector3.Lerp(p.Transform.localPosition, p.Position + offset, _ease);
            p.Transform.localScale = Vector3.Lerp(p.Transform.localScale, Vector3.Scale(p.Scale, scale == default ? Vector3.one : scale), _ease);
        }
        public void Tick(float gameDelta, float realDelta)
        {
            realDelta = Mathf.Max(0, realDelta);
            _clock += realDelta;
            _ease = 1 - Mathf.Exp(-12 * realDelta);
            _gait = Mathf.MoveTowards(_gait, _pose == CharacterPose.Walk ? _speed : 0, realDelta * 4);
            float frequency = AgentId == "emma" ? 4.2f : AgentId == "bob" ? 1.7f : AgentId == "alice" ? 1 : 2.6f;
            _phase += Mathf.Max(0, gameDelta) * frequency * Mathf.PI * 2;
            float wave = Mathf.Sin(_phase), breath = Mathf.Sin(_clock * 2.3f);
            bool seated = _pose.IsSeated();
            float sad = Mood == VelvetMood.Sad ? 1 : 0, nervous = Mood == VelvetMood.Nervous ? 1 : 0;
            float annoyed = Mood == VelvetMood.Annoyed ? 1 : 0, smug = Mood == VelvetMood.Smug ? 1 : 0;
            float happy = Mood == VelvetMood.Happy ? 1 : 0;
            float performance = _pose == CharacterPose.Sing ? (AgentId == "clara" ? 1f : .6f) : 0f;
            float piano = _pose == CharacterPose.Play ? 1f : 0f;
            float speech = _speaking ? Mathf.Sin(_clock * (AgentId == "bob" ? 4 : 10)) : 0;
            float roll = wave * _gait * (AgentId == "bob" ? 9 : AgentId == "emma" ? 5 : 3);
            float bob = Mathf.Abs(wave) * _gait * (AgentId == "clara" ? .12f : .025f);
            if (AgentId == "alice") bob = .07f + .035f * Mathf.Sin(_clock * 1.8f);
            if (seated) { bob *= .1f; roll *= .1f; }
            float jitter = nervous * Mathf.Sin(_clock * 17) * (AgentId == "emma" ? 2.5f : 1.3f);
            Move("Body", new Vector3(sad * 12 - smug * 5 + _gait * 4, 0, roll + jitter + performance * Mathf.Sin(_clock * 1.6f) * 5),
                new Vector3(0, bob + breath * .007f - sad * .025f, 0));
            float arm = (AgentId == "bob" ? 18 : 32) * wave * _gait;
            float gesture = speech * (AgentId == "clara" ? 30 : AgentId == "bob" ? 6 : 18);
            float lift = _speaking ? -25 : -happy * 8 + sad * 12;
            if (seated) lift -= AgentId == "bob" ? 5 : 18;
            if (_pose == CharacterPose.Type) lift = -58 + Mathf.Sin(_clock * 11) * 4;
            float left = lift - arm + gesture * .4f;
            float right = lift + arm - gesture - (_pose == CharacterPose.Sip ? 65 : 0);
            if (_pose == CharacterPose.Perch) right -= 30 + 30 * Mathf.Max(0, Mathf.Sin(_clock * .8f));
            if (piano > 0) { left = -76 + Mathf.Sin(_clock * 5) * 8; right = -78 + Mathf.Sin(_clock * 7.5f + 1.3f) * 9; }
            if (performance > 0) { right = -88; left = -32 + Mathf.Sin(_clock * 1.6f) * 30 * performance; }
            Move("ArmLeft", new Vector3(left, piano * Mathf.Sin(_clock * 1.2f) * 7, annoyed * -42 + nervous * -27 - happy * 18));
            Move("ArmRight", new Vector3(right, -performance * 25 - piano * Mathf.Sin(_clock * 1.4f) * 7, annoyed * 42 + nervous * 27 + happy * 18));
            float seatedLeg = _pose == CharacterPose.Perch || _pose == CharacterPose.Play ? -55 : -75;
            float legs = wave * _gait * (AgentId == "clara" ? 24 : 35);
            Move("LegLeft", new Vector3((seated ? seatedLeg : 0) + legs, 0, smug * -5));
            Move("LegRight", new Vector3((seated ? seatedLeg : 0) + (AgentId == "clara" ? legs : -legs), 0, smug * 5));
            float targetYaw = 0;
            if (_look.HasValue)
            {
                var local = transform.InverseTransformPoint(_look.Value);
                targetYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -40, 40);
            }
            _yaw = Mathf.Lerp(_yaw, targetYaw, 1 - Mathf.Exp(-6 * realDelta));
            float headMotion = AgentId == "alice" || AgentId == "emma" ? .15f : 1f;
            Move("Head", new Vector3(sad * 15 - smug * 9 + speech * 4, _yaw + annoyed * 9, smug * -9 + nervous * 5) * headMotion);
            // Authored eyes, brows and mouths move, rather than replacing the original face.
            string[] eyes = AgentId switch { "clara" => new[]{"Eye","Eye.001"}, "dave" => new[]{"Eye.002","Eye.003"}, "emma" => new[]{"Eye.004","Eye.005"}, "alice" => new[]{"Eye.006","Eye.007"}, _ => Array.Empty<string>() };
            float blink = Mathf.Repeat(_clock + AgentId.Length * .31f, 4.7f) > 4.56f ? .12f : 1;
            foreach (string eye in eyes) Move(eye, Vector3.zero, default, new Vector3(1, blink * (1 + nervous * .2f - annoyed * .3f - smug * .2f), 1));
            Move("Frown", new Vector3(0,0, sad * -20 - happy * 18 + annoyed * 12));
            Move("Frown.001", new Vector3(0,0, sad * 20 + happy * 18 - annoyed * 12));
            string mouth = AgentId == "emma" ? "Gasp" : AgentId == "alice" ? "Mouth" : AgentId == "bob" ? "Beak" : AgentId == "clara" ? "Big note" : "Muzzle";
            Move(mouth, Vector3.zero, default, new Vector3(1 + happy * .15f, 1 + Mathf.Abs(speech) * .4f + nervous * .3f - smug * .2f + performance * (.2f + .2f * Mathf.Sin(_clock * 2)), 1));
            _contacts?.Tick(_pose, _clock, _ease);
            if (_voice != null)
            {
                _voice.volume = .22f * (_audio != null ? _audio.SfxVolume : .8f);
                if (gameDelta <= 0) _voice.Stop();
                _speechClock -= realDelta;
                if (_speaking && Application.isPlaying && gameDelta > 0 && _speechClock <= 0 && gameObject.activeInHierarchy)
                {
                    _voice.PlayOneShot(_clip);
                    _speechClock = AgentId == "bob" ? .32f : AgentId == "emma" ? .16f : .23f;
                }
            }
        }
        void OnDisable() { if (_voice != null) _voice.Stop(); }
        void OnDestroy()
        {
            if (_clip == null) return;
            if (Application.isPlaying) Destroy(_clip); else DestroyImmediate(_clip);
        }
    }
}
