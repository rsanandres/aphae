using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The game's sounds, synthesized in code: no audio files. Each clip
    /// gets a short fade at both ends so it never clicks.
    /// </summary>
    public static class SynthAudio
    {
        public const int SampleRate = 44100;
        const float FadeSeconds = 0.005f;

        /// <summary>A rising blip: something finished, a need restored.</summary>
        public static AudioClip Blip()
        {
            return Build("Blip", 0.09f, (t, n) =>
            {
                float frequency = Mathf.Lerp(880f, 1320f, n);
                return Mathf.Sin(Phase(880f, 1320f, t, 0.09f)) * Mathf.Exp(-n * 5f) * 0.5f + 0f * frequency;
            });
        }

        /// <summary>Three rising notes of a major chord: a new day.</summary>
        public static AudioClip Sting()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f };
            return Build("Sting", 0.5f, (t, n) =>
            {
                float sample = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float local = t - i * 0.11f;
                    if (local < 0f)
                        continue;
                    sample += Mathf.Sin(2f * Mathf.PI * notes[i] * local) * Mathf.Exp(-local * 7f) * 0.3f;
                }
                return sample;
            });
        }

        /// <summary>A soft tick for buttons and look changes.</summary>
        public static AudioClip Click()
        {
            var random = new System.Random(7);
            float low = 0f;
            return Build("Click", 0.02f, (t, n) =>
            {
                float noise = (float)random.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.35f; // gentle low-pass
                return low * (1f - n) * 0.6f;
            });
        }

        /// <summary>A dull thud: that cannot go there.</summary>
        public static AudioClip Thud()
        {
            return Build("Thud", 0.12f, (t, n) => Mathf.Sin(Phase(180f, 90f, t, 0.12f)) * Mathf.Exp(-n * 6f) * 0.5f);
        }

        /// <summary>Room tone: low brown noise with a slow swell, loopable.</summary>
        public static AudioClip RoomTone()
        {
            const float seconds = 6f;
            var random = new System.Random(11);
            float brown = 0f;
            var clip = Build("RoomTone", seconds, (t, n) =>
            {
                brown = Mathf.Clamp(brown + ((float)random.NextDouble() * 2f - 1f) * 0.02f, -1f, 1f);
                brown *= 0.999f;
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / seconds);
                return brown * swell * 0.5f;
            }, fadeSeconds: 0.25f);
            return clip;
        }

        /// <summary>A wordless murmur under conversations, loopable.</summary>
        public static AudioClip Murmur()
        {
            const float seconds = 3f;
            var random = new System.Random(23);
            float band = 0f, lowpass = 0f;
            return Build("Murmur", seconds, (t, n) =>
            {
                float noise = (float)random.NextDouble() * 2f - 1f;
                lowpass += (noise - lowpass) * 0.06f;
                band = lowpass - band * 0.2f;
                // Syllables: the level rises and falls a few times a second.
                float syllable = Mathf.Pow(Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 3.3f * t) * Mathf.Sin(2f * Mathf.PI * 0.7f * t + 1f)), 0.6f);
                return band * syllable * 1.4f;
            }, fadeSeconds: 0.15f);
        }

        // A sine sweep's phase at time t, sweeping from one frequency to another over a duration.
        static float Phase(float from, float to, float t, float duration)
        {
            float k = (to - from) / duration;
            return 2f * Mathf.PI * (from * t + 0.5f * k * t * t);
        }

        static AudioClip Build(string name, float seconds, System.Func<float, float, float> sampleAt, float fadeSeconds = FadeSeconds)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));
            var samples = new float[count];
            int fade = Mathf.Max(1, Mathf.RoundToInt(fadeSeconds * SampleRate));
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float envelope = Mathf.Min(1f, Mathf.Min(i, count - 1 - i) / (float)fade);
                samples[i] = Mathf.Clamp(sampleAt(t, i / (float)count), -1f, 1f) * envelope;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }
    }
}
