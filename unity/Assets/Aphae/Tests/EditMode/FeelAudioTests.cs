using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class FeelAudioTests
    {
        [Test]
        public void EasingCurvesStartAtZeroAndEndAtOne()
        {
            foreach (System.Func<float, float> ease in new System.Func<float, float>[] { Ease.OutCubic, Ease.OutBack, Ease.OutElastic })
            {
                Assert.AreEqual(0f, ease(0f), 0.0001f);
                Assert.AreEqual(1f, ease(1f), 0.0001f);
                Assert.AreEqual(1f, ease(5f), 0.0001f, "clamped past the end");
            }
            Assert.Greater(Ease.OutCubic(0.5f), 0.5f, "out-cubic runs ahead of linear");
            float peak = 0f;
            for (float t = 0f; t <= 1f; t += 0.01f)
                peak = Mathf.Max(peak, Ease.OutBack(t));
            Assert.That(peak, Is.InRange(1.05f, 1.15f), "out-back overshoots by about a tenth");
        }

        [Test]
        public void SynthesizedClipsAreAudibleAndNeverClick()
        {
            var clips = new[] { SynthAudio.Blip(), SynthAudio.Sting(), SynthAudio.Click(), SynthAudio.Thud(), SynthAudio.RoomTone(), SynthAudio.Murmur() };
            foreach (var clip in clips)
            {
                Assert.Greater(clip.length, 0.015f, clip.name);
                var samples = new float[clip.samples];
                clip.GetData(samples, 0);
                Assert.AreEqual(0f, samples[0], 0.001f, clip.name + " starts silent");
                Assert.AreEqual(0f, samples[samples.Length - 1], 0.001f, clip.name + " ends silent");
                float peak = 0f;
                foreach (float sample in samples)
                    peak = Mathf.Max(peak, Mathf.Abs(sample));
                Assert.That(peak, Is.InRange(0.02f, 1f), clip.name + " peak");
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void TheBlipRisesInPitch()
        {
            var clip = SynthAudio.Blip();
            var samples = new float[clip.samples];
            clip.GetData(samples, 0);
            int Crossings(int from, int to)
            {
                int count = 0;
                for (int i = from + 1; i < to; i++)
                    if (samples[i - 1] <= 0f && samples[i] > 0f)
                        count++;
                return count;
            }
            int half = samples.Length / 2;
            Assert.Greater(Crossings(half, samples.Length), Crossings(0, half), "more cycles in the second half");
            Object.DestroyImmediate(clip);
        }

        [Test]
        public void EverySourceFollowsItsVolumeGroup()
        {
            var root = new GameObject("Audio Test");
            var audio = AudioDirector.Create(root.transform);
            float music = audio.MusicVolume, sfx = audio.SfxVolume;
            try
            {
                audio.MusicVolume = 1f;
                audio.SfxVolume = 1f;
                float bedFull = audio.Bed.volume;
                Assert.Greater(bedFull, 0f);
                Assert.AreEqual(1f, audio.OneShotSource.volume, 0.0001f);

                audio.MusicVolume = 0.5f;
                Assert.AreEqual(bedFull * 0.5f, audio.Bed.volume, 0.0001f);
                Assert.AreEqual(1f, audio.OneShotSource.volume, 0.0001f, "music does not touch effects");

                audio.SfxVolume = 0f;
                Assert.AreEqual(0f, audio.OneShotSource.volume);
                Assert.AreEqual(0f, audio.MurmurSource.volume);

                audio.SfxVolume = 1f;
                audio.SetDucked(true);
                Assert.AreEqual(0.5f, audio.OneShotSource.volume, 0.0001f, "paused is half as loud");
                Assert.AreEqual(bedFull * 0.25f, audio.Bed.volume, 0.0001f);
                audio.SetDucked(false);
                Assert.AreEqual(1f, audio.OneShotSource.volume, 0.0001f);

                Assert.IsNotNull(audio.Bed.clip);
                Assert.IsTrue(audio.Bed.loop);
                Assert.AreEqual(0f, audio.Bed.spatialBlend);
            }
            finally
            {
                audio.MusicVolume = music;
                audio.SfxVolume = sfx;
                Object.DestroyImmediate(root);
            }
        }
    }
}
