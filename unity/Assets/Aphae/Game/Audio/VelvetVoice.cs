using UnityEngine;
namespace Aphae.Game
{
    /// <summary>Original short mono voices, synthesized entirely from oscillators.</summary>
    public static class VelvetVoice
    {
        public static AudioClip Create(string id)
        {
            const int rate = 24000;
            float frequency = id switch { "clara" => 380, "dave" => 180, "bob" => 125, "emma" => 620, "alice" => 270, _ => 300 };
            float duration = id == "bob" ? .11f : .075f;
            var samples = new float[(int)(duration * rate)];
            float phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate, u = (float)i / (samples.Length - 1);
                float glide = id == "emma" ? 1 + u * .5f : id == "dave" ? 1 - u * .3f : 1 + .07f * Mathf.Sin(t * 85);
                phase += 2 * Mathf.PI * frequency * glide / rate;
                float tone = Mathf.Sin(phase);
                if (id == "clara") tone += .3f * Mathf.Sin(phase * 2);
                if (id == "dave") tone += .35f * Mathf.Sin(phase * 3);
                if (id == "alice") tone *= Mathf.Sin(t * 40) * .3f + .7f;
                float envelope = Mathf.Min(1, t / .005f) * Mathf.Min(1, (duration - t) / .008f);
                samples[i] = .45f * tone * envelope * (1 - u * .6f);
            }
            samples[0] = samples[samples.Length - 1] = 0;
            var clip = AudioClip.Create("Velvet voice " + id, samples.Length, 1, rate, false);
            clip.hideFlags = HideFlags.DontSave;
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
