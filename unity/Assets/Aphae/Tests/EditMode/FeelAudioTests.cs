using System.Reflection;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class FeelAudioTests
    {
        [Test]
        public void MissingCardOrSetDoesNotStartAStationCue()
        {
            // Before the set and audio are wired, either callback reaching audio would throw.
            var host = new GameObject("Unbound feel");
            host.SetActive(false);
            try
            {
                var root = host.AddComponent<GameRoot>();
                var feel = host.AddComponent<FeelDirector>();
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(FeelDirector).GetField("_root", hidden).SetValue(feel, root);
                typeof(FeelDirector).GetMethod("OnCardPlaced", hidden).Invoke(feel, new object[] { null, null, true });
                typeof(FeelDirector).GetMethod("OnInteractionStarted", hidden).Invoke(feel, new object[] { null, null });
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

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
        public void PlaceClipsAreQuietAndHaveCleanJoinsAfterImport()
        {
            foreach (string name in new[] { "studio", "velvet", "arcade", "pool", "story_room",
                         "keys", "cup", "piano", "credit", "puck", "splash", "card" })
            {
                var clip = Resources.Load<AudioClip>("Places/" + name);
                Assert.IsNotNull(clip, name);
                var samples = new float[clip.samples * clip.channels];
                Assert.IsTrue(clip.GetData(samples, 0), name);
                double power = 0;
                float peak = 0;
                foreach (float sample in samples)
                {
                    power += sample * sample;
                    peak = Mathf.Max(peak, Mathf.Abs(sample));
                }
                Assert.That(peak, Is.InRange(.05f, .95f), name);
                Assert.Less(Mathf.Abs(samples[0] - samples[samples.Length - 1]), .02f, name);
                if (clip.length > 10f)
                    Assert.That(System.Math.Sqrt(power / samples.Length), Is.InRange(.04, .065), name);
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
        public void AmbienceMuteSurvivesRecreationWithoutReplacingEitherVolume()
        {
            var root = new GameObject("Audio Test");
            try
            {
                var audio = AudioDirector.Create(root.transform);
                audio.MusicVolume = .65f;
                audio.SfxVolume = .8f;
                audio.AmbienceMuted = true;
                Object.DestroyImmediate(audio.gameObject);
                audio = AudioDirector.Create(root.transform);
                Assert.IsTrue(audio.AmbienceMuted);
                Assert.AreEqual(0f, audio.Bed.volume);
                Assert.AreEqual(.8f, audio.OneShotSource.volume, .001f);
                audio.AmbienceMuted = false;
                Assert.AreEqual(.35f * .65f, audio.Bed.volume, .001f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void EverySourceFollowsItsVolumeGroup()
        {
            var root = new GameObject("Audio Test");
            var audio = AudioDirector.Create(root.transform);
            float music = audio.MusicVolume, sfx = audio.SfxVolume;
            try
            {
                audio.AmbienceMuted = false;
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
