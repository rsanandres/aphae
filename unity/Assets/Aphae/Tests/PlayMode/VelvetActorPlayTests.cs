using System.Collections;
using System.Linq;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class VelvetActorPlayTests
    {
        [UnityTest]
        public IEnumerator CastSurvivesSetSwitchAndSpeechUsesTheEffectsGain()
        {
            int vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            try
            {
                yield return SceneManager.LoadSceneAsync("Office");
                var root = Object.FindFirstObjectByType<GameRoot>();
                root.Loop.StartRun();
                foreach (string set in new[]{"office","studio","velvet","office"})
                {
                    root.Sets.Activate(set);
                    yield return null;
                    Assert.AreEqual(set == "office" ? 3 : 5,root.AgentViews.Count);
                    if (set == "office") CollectionAssert.AreEqual(new[]{"alice","bob","clara"}, root.AgentViews.Select(v=>v.Agent.Id));
                    foreach (var view in root.AgentViews)
                    {
                        Assert.IsInstanceOf<VelvetCharacter>(view.Visual);
                        var actor = (VelvetCharacter)view.Visual;
                        Assert.AreEqual(view.Agent.Id,actor.AgentId);
                        float top = actor.GetComponentsInChildren<Renderer>().Max(r=>r.bounds.max.y);
                        Assert.Greater(actor.BubbleAnchor.position.y,top-.03f);
                    }
                }
                var audio = Object.FindFirstObjectByType<AudioDirector>();
                float volume = audio.SfxVolume;
                var persistence = typeof(AudioDirector).GetProperty("PersistSettings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                bool persist = (bool)persistence.GetValue(audio);
                persistence.SetValue(audio, false);
                var speaker = (VelvetCharacter)root.AgentViews[0].Visual;
                var source = speaker.GetComponent<AudioSource>();
                try
                {
                    audio.SfxVolume = 0;
                    speaker.SetSpeaking(true); speaker.Tick(.02f,.02f);
                    Assert.AreEqual(0,source.volume);
                    audio.SfxVolume = .7f;
                    speaker.Tick(.4f,.4f);
                    Assert.That(source.volume,Is.EqualTo(.154f).Within(.001f));
                    Assert.IsTrue(source.isPlaying);
                    speaker.SetSpeaking(false);
                    Assert.IsFalse(source.isPlaying);
                    speaker.SetSpeaking(true); speaker.Tick(0,.4f);
                    Assert.IsFalse(source.isPlaying,"paused speech must be silent");
                }
                finally { speaker.SetSpeaking(false); audio.SfxVolume = volume; persistence.SetValue(audio, persist); }
            }
            finally { QualitySettings.vSyncCount = vsync; }
        }
    }
}
