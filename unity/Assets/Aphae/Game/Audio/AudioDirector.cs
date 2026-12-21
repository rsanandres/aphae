using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Plays the game's sounds through one gain layer with two volumes,
    /// music (the room's ambient bed) and effects. Every source multiplies
    /// its own level by its group's volume, so the settings sliders reach
    /// everything. A real AudioMixer asset would replace this layer.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        const string MuteKey = "aphae.ambience.muted";
        const string MusicKey = "aphae.volume.music", SfxKey = "aphae.volume.sfx";
        const float BedLevel = 0.35f, MurmurLevel = 0.3f, PausedDuck = 0.5f; // -6 dB while paused

        AudioSource _bed, _murmur, _oneShot, _station;
        GameRoot _root;
        AudioClip _wanted;
        float _fade = 1f, _speechGain = 1f, _nextCue;
        bool _muted;
        AudioClip _blip, _sting, _click, _thud, _roomTone, _murmurClip;
        float _music = 0.7f, _sfx = 0.8f, _murmurTarget, _murmurLevel;
        bool _ducked;

        internal bool PersistSettings { get; set; } = true;

        public float MusicVolume
        {
            get => _music;
            set { _music = Mathf.Clamp01(value); if (PersistSettings) PlayerPrefs.SetFloat(MusicKey, _music); ApplyVolumes(); }
        }

        public float SfxVolume
        {
            get => _sfx;
            set { _sfx = Mathf.Clamp01(value); if (PersistSettings) PlayerPrefs.SetFloat(SfxKey, _sfx); ApplyVolumes(); }
        }

        public bool AmbienceMuted
        {
            get => _muted;
            set
            {
                _muted = value;
                if (PersistSettings) PlayerPrefs.SetInt(MuteKey, value ? 1 : 0);
                ApplyVolumes();
            }
        }

        public AudioSource StationSource => _station;
        public AudioSource Bed => _bed;
        public AudioSource MurmurSource => _murmur;
        public AudioSource OneShotSource => _oneShot;
        public int PlayedCount { get; private set; }

        public static AudioDirector Create(Transform parent)
        {
            var go = new GameObject("Audio");
            go.transform.SetParent(parent, false);
            var director = go.AddComponent<AudioDirector>();
            director.Init();
            return director;
        }

        void Init()
        {
            _root = GetComponentInParent<GameRoot>();
            _muted = PlayerPrefs.GetInt(MuteKey, 0) != 0;
            _music = PlayerPrefs.GetFloat(MusicKey, _music);
            _sfx = PlayerPrefs.GetFloat(SfxKey, _sfx);
            _blip = SynthAudio.Blip();
            _sting = SynthAudio.Sting();
            _click = SynthAudio.Click();
            _thud = SynthAudio.Thud();

            _roomTone = SynthAudio.RoomTone();
            _murmurClip = SynthAudio.Murmur();

            _bed = MakeSource("Ambient Bed", _roomTone, loop: true);
            _murmur = MakeSource("Murmur", _murmurClip, loop: true);
            _oneShot = MakeSource("One Shots", null, loop: false);
            _station = MakeSource("Station", null, loop: false);
            // The saved place is bound later in Awake. Never start the office underneath it.
            if (_root == null) SetPlace(null);
            else ApplyVolumes();
        }

        internal void SetPlace(string id)
        {
            var clip = id switch
            {
                "studio" or "velvet" or "arcade" or "pool" or "story_room" => Resources.Load<AudioClip>("Places/" + id),
                _ => _roomTone
            };
            _station.Stop();
            _nextCue = Time.unscaledTime + .25f;
            if (_wanted == clip) return;
            bool first = _wanted == null;
            _wanted = clip;
            _murmurLevel = _murmurTarget = 0f;
            if (first)
            {
                _bed.clip = clip;
                if (_root != null) _fade = 0f;
                StartLoops();
            }
            ApplyVolumes();
        }

        internal void Station(string cue)
        {
            // At high speed several stations can start on one frame. Keep only one voice.
            if (_sfx == 0f || _ducked || _root.Hushed || Time.unscaledTime < _nextCue || _station.isPlaying)
                return;
            _station.clip = Resources.Load<AudioClip>("Places/" + cue);
            _station.Play();
            _nextCue = Time.unscaledTime + .85f;
        }

        // Called after the entire office hierarchy, including the child sources, is active.
        internal void ResumeAmbience()
        {
            // The gallery disables every source. Resume directly in the current room,
            // even when it interrupted the previous room's fade.
            _bed.clip = _wanted;
            _fade = 1f;
            StartLoops();
        }

        void StartLoops()
        {
            ApplyVolumes();
            if (!Application.isPlaying || !isActiveAndEnabled)
                return;
            if (!_bed.isPlaying) _bed.Play();
            if (!_murmur.isPlaying) _murmur.Play();
        }

        // The clips are made at runtime and marked DontSave, so nothing else ever frees them:
        // without this every new day, and every Play session in the Editor, left a set behind.
        void OnDestroy()
        {
            foreach (var clip in new[] { _blip, _sting, _click, _thud, _roomTone, _murmurClip })
            {
                if (clip == null)
                    continue;
                if (Application.isPlaying)
                    Destroy(clip);
                else
                    DestroyImmediate(clip);
            }
        }

        AudioSource MakeSource(string sourceName, AudioClip clip, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 0f; // interface and ambience are not positioned
            source.ignoreListenerPause = true;
            return source;
        }

        /// <summary>Lower everything by half while the game is paused.</summary>
        public void SetDucked(bool ducked)
        {
            _ducked = ducked;
            ApplyVolumes();
        }

        /// <summary>Fade the conversation murmur in or out.</summary>
        public void SetMurmur(bool on) => _murmurTarget = on ? 1f : 0f;

        void ApplyVolumes()
        {
            float duck = _ducked ? PausedDuck : 1f;
            _bed.volume = _muted ? 0f : BedLevel * _music * duck * _fade * _speechGain;
            _station.volume = .28f * _sfx * duck * _speechGain;
            _murmur.volume = MurmurLevel * _sfx * duck * _murmurLevel;
            _oneShot.volume = _sfx * duck;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            bool speaking = _root != null && !_root.Hushed &&
                (_root.Bubbles.VisibleCount > 0 || _root.ActiveSim.Conversations.Active.Count > 0 ||
                 (_root.CloseUp != null && _root.CloseUp.Active));
            float speech = speaking ? .32f : 1f;
            bool changing = _bed.clip != _wanted;
            if (!changing && _fade == 1f && _speechGain == speech && _murmurLevel == _murmurTarget)
                return;

            _speechGain = Mathf.MoveTowards(_speechGain, speech, dt * (speaking ? 9f : 1.4f));
            _murmurLevel = Mathf.MoveTowards(_murmurLevel, _murmurTarget, dt * 2.5f);
            // Fade through silence on one loop. Rapid changes replace only the destination.
            _fade = Mathf.MoveTowards(_fade, changing ? 0f : 1f, dt * (changing ? 10f : 4f));
            ApplyVolumes();
            if (changing && _fade == 0f)
            {
                _bed.Stop();
                _bed.clip = _wanted;
                _bed.Play();
            }
        }

        public void PlayBlip() => Play(_blip, 1f, 0.08f);
        public void PlaySting() => Play(_sting, 1f, 0f);
        public void PlayClick() => Play(_click, 0.8f, 0.05f);
        public void PlayThud() => Play(_thud, 0.9f, 0.05f);

        // Vary the pitch a little so repeats do not grate.
        void Play(AudioClip clip, float level, float pitchSpread)
        {
            _oneShot.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
            _oneShot.PlayOneShot(clip, level);
            PlayedCount++;
        }
    }
}
