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
        const string MusicKey = "aphae.volume.music", SfxKey = "aphae.volume.sfx";
        const float BedLevel = 0.35f, MurmurLevel = 0.3f, PausedDuck = 0.5f; // -6 dB while paused

        AudioSource _bed, _murmur, _oneShot;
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
            ResumeAmbience();
        }

        // Called after the entire office hierarchy, including the child sources, is active.
        internal void ResumeAmbience()
        {
            if (_bed == null || _murmur == null || _oneShot == null)
                return;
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
            _bed.volume = BedLevel * _music * duck;
            _murmur.volume = MurmurLevel * _sfx * duck * _murmurLevel;
            _oneShot.volume = _sfx * duck;
        }

        void Update()
        {
            if (!Mathf.Approximately(_murmurLevel, _murmurTarget))
            {
                _murmurLevel = Mathf.MoveTowards(_murmurLevel, _murmurTarget, Time.unscaledDeltaTime * 2.5f);
                ApplyVolumes();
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
