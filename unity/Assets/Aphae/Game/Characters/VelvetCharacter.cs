using System;
using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    public enum VelvetMood { Happy, Annoyed, Sad, Nervous, Smug }

    /// <summary>Five rigid-part performers. All geometry is from the editable Velvet originals.
    /// Each actor has independent pivots; there is no Animator or shared skeleton.</summary>
    public sealed partial class VelvetCharacter : MonoBehaviour, ICharacterVisual, ICharacterPortrait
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
        string[] _eyes;
        CharacterPose _pose;
        Vector3? _look;
        float _clock, _phase, _speed, _gait, _yaw, _speechClock, _ease = 1;
        bool _speaking, _whispering;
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
        /// <summary>The face part a whisper hand aims at. The Head pivot is the neck.</summary>
        public static string MouthPart(string id) => id switch
        {
            "emma" => "Gasp", "alice" => "Mouth", "bob" => "Beak", "clara" => "Big note", _ => "Muzzle"
        };
        /// <summary>The mesh a whisper moves. ArmRight is its parent, on the speaker's left.</summary>
        public static string RightHandPart(string id) => id switch
        {
            "clara" => "Dot.001", "dave" => "Paw.001", "bob" => "Wing.001", "emma" => "Dot.010", _ => "Hand.001"
        };
        public static string ModelFor(string id) => id switch
        {
            "clara" => "Pip", "dave" => "Mona", "bob" => "Dot", "emma" => "Peel", "alice" => "Boo", _ => null
        };
        public static string DisplayName(AgentSim agent) => CastNames.Of(agent);
        public static VelvetCharacter Create(Transform parent, GameObject prefab, string id)
        {
            var go = Instantiate(prefab, parent, false);
            var actor = go.AddComponent<VelvetCharacter>();
            actor.AgentId = id;
            actor._eyes = id switch
            {
                "clara" => new[]{"Eye","Eye.001","Dot.004","Dot.006"},
                "dave" => new[]{"Eye.002","Eye.003","Pupil","Pupil.001"},
                "emma" => new[]{"Eye.004","Eye.005","Pupil.002","Pupil.003"},
                "alice" => new[]{"Eye.006","Eye.007"}, _ => Array.Empty<string>()
            };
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
        public void SetWhispering(bool whispering) => _whispering = whispering;
        public void SetSpeaking(bool speaking)
        {
            if (speaking && !_speaking) _speechClock = 0;
            _speaking = speaking;
            if (!speaking && _voice != null) _voice.Stop();
        }
        void Move(string name, Vector3 angles, Vector3 offset = default, Vector3 scale = default, float ease = -1f)
        {
            if (!_parts.TryGetValue(name, out var p)) return;
            float k = ease >= 0f ? ease : _ease;
            p.Transform.localRotation = Quaternion.Slerp(p.Transform.localRotation, p.Rotation * Quaternion.Euler(angles), k);
            p.Transform.localPosition = Vector3.Lerp(p.Transform.localPosition, p.Position + offset, k);
            p.Transform.localScale = Vector3.Lerp(p.Transform.localScale, Vector3.Scale(p.Scale, scale == default ? Vector3.one : scale), k);
        }
        public void Tick(float gameDelta, float realDelta)
        {
            realDelta = Mathf.Max(0, realDelta);
            _clock += realDelta;
            _ease = 1 - Mathf.Exp(-12 * realDelta);
            // Gait is eased on wall time. At 2x and 3x that low-pass eats the stride,
            // so the limbs follow the faster game clock instead of freezing in place.
            if (realDelta > 0f && gameDelta > realDelta)
                _ease = 1f - Mathf.Exp(-12f * gameDelta);
            _contacts.BeginFrame();
            _gait = _pose == CharacterPose.Walk
                ? Mathf.MoveTowards(_gait, _speed, realDelta * 4)
                : 0f;
            float frequency = AgentId == "emma" ? 4.2f : AgentId == "bob" ? 1.7f : AgentId == "alice" ? 1 : 2.6f;
            _phase += Mathf.Max(0, gameDelta) * frequency * Mathf.PI;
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
            // These heads are bigger than the primitive cast, so the old lean put the faces through each other.
            // A whisper is a small tilt and one hand by the mouth. The bodies ease apart in the picture only.
            bool hush = _whispering && !seated && (_pose == CharacterPose.Idle || _pose == CharacterPose.Talk);
            float whisper = hush ? 8f : 0f;
            float targetYaw = 0;
            if (_look.HasValue)
            {
                var local = transform.InverseTransformPoint(_look.Value);
                targetYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -40, 40);
            }
            _yaw = Mathf.Lerp(_yaw, targetYaw, 1 - Mathf.Exp(-6 * realDelta));
            Vector3 head = new Vector3(sad * 15 - smug * 9 + speech * 4, _yaw + annoyed * 9, smug * -9 + nervous * 5);
            // A smug or sad pitch shares this axis. While they whisper, the small tilt is the one that shows.
            float moodPitch = hush ? 0f : (sad * 12f - smug * 5f);
            Vector3 body = new Vector3(moodPitch + _gait * 4 + whisper, 0, roll + jitter + performance * Mathf.Sin(_clock * 1.6f) * 5);
            if (!hush) DuetPose(ref body, ref head);
            var interview = InterviewPose();
            if (interview != null)
            {
                body = interview.Body + Vector3.right * breath;
                head = interview.Head + Vector3.right * (speech * 3f + breath);
            }
            // Peel's head pivot swings the stem, so her nod stays small.
            if (AgentId == "emma") head *= .15f;
            if (AgentId == "alice")
            {
                // The sheet is one mesh, dome and body together. A look turns the whole ghost.
                // The talking nod stays off the body, so a caption does not rock it.
                // The eyes and the mouth stay on the head, and the hands stay on the arms.
                body += hush ? new Vector3(0f, head.y, 0f) * .35f : new Vector3(head.x - speech * 4f, head.y, head.z) * .35f;
                head = Vector3.zero;
            }
            bool pool = _pool != PoolAction.None;
            Vector3 offset = new Vector3(0, bob + breath * .007f - sad * .025f, hush ? (AgentId == "alice" ? -.245f : -.12f) : 0f);
            Vector3 leftHand = default, rightHand = default;
            float lids = 1, shield = 0;
            if (pool)
                PoolPose(gameDelta, breath, ref body, ref offset, ref head, out leftHand, out rightHand, out lids, out shield);
            bool arcade = _arcade != null && _pose is CharacterPose.Cabinet or CharacterPose.Hockey or CharacterPose.Dance;
            if (arcade)
                ArcadePose(ref body, ref offset, ref head, out leftHand, out rightHand);
            if (interview != null)
            {
                var hip = Vector3.up * HipHeight;
                offset = hip - Quaternion.Euler(body) * hip;
                if (_visit.Question == BoothQuestion.Bluff) lids = .72f;
            }
            bool story = _station != null && interview == null;
            bool wallWhisper = hush && _station == OfficeObject.CardWall;
            if (story)
            {
                // Keep advancing the stroke, but let a whisper own the lean and gaze.
                var lean = body;
                var retreat = offset;
                var gaze = head;
                StoryPose(gameDelta, ref body, ref offset, ref head, ref lids);
                if (wallWhisper) (body, offset, head) = (lean, retreat, gaze);
            }
            if (GestureNow != Gesture.None) CornerPose(ref body, ref offset, ref head, ref lids);
            Move("Body", body, offset, ease: arcade || (seated && !pool && !story) ? 1f : -1f);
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
            // Boo's face is only eyes and a mouth, so happy, nervous and smug have to
            // disagree on both arms or the three read as one pose.
            if (AgentId == "alice" && piano == 0 && performance == 0 && _pose != CharacterPose.Walk && !_speaking && !hush)
            {
                if (happy > 0) { left = -150f; right = -150f; }
                else if (nervous > 0) { left = -6f; right = -6f; }
                else if (smug > 0) { left = -18f; right = -130f; }
            }
            float armZ = annoyed * 42 + nervous * 27 + happy * 18;
            if (AgentId == "alice")
            {
                if (happy > 0) armZ = 8f;
                else if (nervous > 0) armZ = 55f;
                else if (smug > 0) armZ = 0f;
            }
            float rightYaw = -performance * 25 - piano * Mathf.Sin(_clock * 1.4f) * 7;
            Move("ArmLeft", interview?.ArmLeft ?? new Vector3(left, piano * Mathf.Sin(_clock * 1.2f) * 7, -armZ));
            Move("ArmRight", interview?.ArmRight ?? new Vector3(right, rightYaw, armZ));
            // A human knee bend lifts these feet off the footrest: the claws, loafers and
            // boots are authored forward, so perched and piano poses keep them flat and
            // set them down on the rest instead.
            bool footrest = _pose == CharacterPose.Perch || _pose == CharacterPose.Play;
            float seatedLeg = footrest ? 0f : -75f;
            // Once they are on the seat the stride is over, and the plant does not wait
            // on wall-clock easing or a fast test frame never puts the sole down.
            float legs = seated ? 0f : wave * _gait * (AgentId == "clara" ? 24 : 35);
            float plant = seated ? 1f : -1f;
            // A smug knee-out reads as a tipped loafer once the cast is at set scale.
            float knee = footrest ? 0f : smug * 5f;
            if (!pool)
            {
                Move("LegLeft", new Vector3((seated ? seatedLeg : 0) + legs, 0, -knee), ease: plant);
                Move("LegRight", new Vector3((seated ? seatedLeg : 0) + (AgentId == "clara" ? legs : -legs), 0, knee), ease: plant);
            }
            Vector3 planted = Vector3.zero;
            if (seated && footrest && !pool)
            {
                planted = AgentId switch
                {
                    "bob" => new Vector3(0f, -0.213f, 0.001f),
                    "clara" => new Vector3(0f, 0.060f, 0.171f),
                    "emma" => new Vector3(0f, -0.099f, 0.124f),
                    _ => Vector3.zero
                };
            }
            Move("Feet", Vector3.zero, planted, ease: plant);
            Move("Feet.001", Vector3.zero, planted, ease: plant);
            Move("Loafer", Vector3.zero, planted, ease: plant);
            Move("Loafer.001", Vector3.zero, planted, ease: plant);
            Move("Boot", Vector3.zero, planted, ease: plant);
            Move("Boot.001", Vector3.zero, planted, ease: plant);
            if (arcade) PlantArcadeFeet();
            Move("Head", head);
            // Authored eyes, brows and mouths move, rather than replacing the original face.
            float blink = Mathf.Repeat(_clock + AgentId.Length * .31f, 4.7f) > 4.56f ? .12f : 1;
            blink *= lids;
            foreach (string eye in _eyes) Move(eye, Vector3.zero, default, new Vector3(1, blink * (1 + nervous * .2f - annoyed * .3f - smug * .2f), 1));
            Move("Frown", new Vector3(0,0, sad * -20 - happy * 18 + annoyed * 12));
            Move("Frown.001", new Vector3(0,0, sad * 20 + happy * 18 - annoyed * 12));
            string mouth = MouthPart(AgentId);
            var mouthScale = new Vector3(1 + happy * .15f, 1 + Mathf.Abs(speech) * .4f + nervous * .3f - smug * .2f + performance * (.2f + .2f * Mathf.Sin(_clock * 2)), 1);
            if (AgentId == "alice")
            {
                float talk = Mathf.Abs(speech);
                if (happy > 0) mouthScale = new Vector3(1.5f, 1.15f + talk * .35f, 1f);
                else if (nervous > 0) mouthScale = new Vector3(.7f, .5f + talk * .5f, 1f);
                else if (smug > 0) mouthScale = new Vector3(1.25f, .65f + talk * .15f, 1f);
            }
            Move(mouth, Vector3.zero, default, mouthScale);
            if (AgentId == "dave") Move("Muzzle.001", Vector3.zero, default, mouthScale);
            // Follow the animated face after the turn and recoil have been applied.
            // Pip and Peel bring both hands just below the eyes, clear of the cheeks.
            if (shield > 0)
            {
                var face = _parts["Head"].Transform;
                var guard = face.TransformVector(AgentId == "clara"
                    ? new Vector3(0, -.095f, .13f) : new Vector3(0, -.025f, .11f));
                rightHand = Vector3.Lerp(rightHand, _parts[_eyes[0]].Transform.position + guard, shield);
                leftHand = Vector3.Lerp(leftHand, _parts[_eyes[1]].Transform.position + guard, shield);
            }
            // The Head pivot is the neck. ArmRight sits on the speaker's left, so the hand stays on that side of the mouth.
            // Boo's hand is large enough to cross the gap, so hers sits further aside and a little back.
            if (hush && _parts.TryGetValue(mouth, out var lips))
            {
                Vector3 at = lips.Transform.position;
                var rend = lips.Transform.GetComponent<Renderer>();
                if (rend != null) at = rend.bounds.center;
                if (AgentId == "dave" && _parts.TryGetValue("Muzzle.001", out var half))
                {
                    var other = half.Transform.GetComponent<Renderer>();
                    if (other != null) at = (at + other.bounds.center) * 0.5f;
                }
                float s = Mathf.Abs(transform.lossyScale.x);
                float ahead = AgentId == "alice" ? -.117f : .035f;
                float side = AgentId == "alice" ? -.329f : -.05f;
                if (AgentId == "alice") at -= Vector3.up * (.075f * s);
                if (wallWhisper) side *= PickerSide;
                Vector3 beside = at + transform.forward * (ahead * s) + transform.right * (side * s);
                if (wallWhisper) StoryHands(beside);
                else _contacts.Whisper(beside, _ease);
            }
            // glTF mirrors X. ArmLeft sits on the positive side of the imported rig.
            else if (GestureNow != Gesture.None) CornerHands();
            else if (Reaction != VelvetReaction.None) AudienceHands();
            else if (pool) _contacts.HoldBoth(rightHand, leftHand, Mathf.Lerp(_ease, 1, shield));
            else if (arcade) _contacts.HoldBoth(rightHand, leftHand, 1f, arcade: true);
            else if (!story || !StoryHands())
                _contacts.Tick(_pose, _clock, _ease, _harmony);
            UpdateStoryProps(realDelta);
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
