using System.Collections;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class PlaceSoundTests
    {
        [UnityTest]
        public IEnumerator OneBedFollowsThePlaceAndDucksIndependentlyOfPauseAndMute()
        {
            yield return SceneManager.LoadSceneAsync("Office");
            var root = Object.FindFirstObjectByType<GameRoot>();
            root.Loop.StartRun();
            root.enabled = false; // Step only when this test asks.
            try
            {
                var audio = root.Audio;
                audio.AmbienceMuted = false;
                audio.MusicVolume = 1f;
                audio.SfxVolume = .5f;
                var source = audio.Bed;
                foreach (var id in new[] { "studio", "velvet", "arcade", "pool", "story_room", "office", "studio" })
                {
                    root.Sets.Activate(id);
                    Assert.IsFalse(audio.StationSource.isPlaying);
                    yield return new WaitForSecondsRealtime(.55f);
                    Assert.AreSame(source, audio.Bed);
                    Assert.IsTrue(source.loop && source.isPlaying);
                    Assert.AreEqual(id == "office" ? "RoomTone" : id, source.clip.name);
                    Assert.AreEqual(.35f, source.volume, .001f);
                    Assert.AreEqual(4, audio.GetComponentsInChildren<AudioSource>().Length);
                }

                var speaker = root.AgentViews[0];
                root.Bubbles.Show(speaker, "Hello", 10f);
                yield return new WaitForSecondsRealtime(.2f);
                Assert.AreEqual(.35f * .32f, source.volume, .001f);
                Assert.AreEqual(.28f * .5f * .32f, audio.StationSource.volume, .001f);
                Assert.AreEqual(.5f, audio.OneShotSource.volume);
                root.Loop.Pause();
                Assert.AreEqual(.35f * .32f * .5f, source.volume, .001f);
                root.Shell.SettingsButton.onClick.Invoke();
                root.Shell.AmbienceButton.onClick.Invoke();
                Assert.AreEqual(0f, source.volume);
                Assert.AreEqual(.25f, audio.OneShotSource.volume);
                root.Bubbles.Hide(speaker);
                root.Sets.Activate("pool");
                root.Sets.Activate("velvet");
                yield return new WaitForSecondsRealtime(.7f);
                Assert.AreEqual("velvet", source.clip.name);
                Assert.AreEqual(0f, source.volume);
                root.Shell.AmbienceButton.onClick.Invoke();
                Assert.AreEqual(.175f, source.volume, .001f);
                audio.SfxVolume = 0;
                Assert.AreEqual(0, audio.StationSource.volume);
                Assert.AreEqual(.175f, source.volume, .001f);
            }
            finally
            {
                root.Loop.Resume();
                root.enabled = true;
            }
        }

        [UnityTest]
        public IEnumerator PianoStartsOnlyOnUseAndLeavesTheSameSimulation()
        {
            yield return SceneManager.LoadSceneAsync("Office");
            var root = Object.FindFirstObjectByType<GameRoot>();
            root.Loop.StartRun();
            root.enabled = false;
            try
            {
                root.Audio.SfxVolume = 1;
                var set = PlayableSetDefinition.Load("velvet");
                var watched = PlayableSetBuilder.CreateSimulation(set, 91);
                var alone = PlayableSetBuilder.CreateSimulation(set, 91);
                root.Sets.Show("velvet", watched);
                yield return new WaitForSecondsRealtime(.5f);
                var station = root.Audio.StationSource;
                Assert.IsFalse(station.isPlaying);
                foreach (var sim in new[] { watched, alone })
                {
                    sim.EarlySocialHook = false;
                    sim.Brain = _ => Decision.Idle;
                    var piano = sim.Office.Objects.First(o => o.Id == "piano");
                    sim.Agents[0].Execute(Decision.GoTo(piano));
                    for (int i = 0; i < 1200 && sim.Agents[0].UsingObject != piano; ++i)
                        sim.Tick(1f / 60);
                    Assert.AreSame(piano, sim.Agents[0].UsingObject);
                }
                Assert.IsTrue(station.isPlaying);
                Assert.AreEqual("piano", station.clip.name);
                byte[] Save(Simulation sim) => SavedGame.Write("velvet", 91,
                    new[] { new SavedGame.PlayedPlace("velvet", sim) });
                CollectionAssert.AreEqual(Save(alone), Save(watched));
                root.Sets.Activate("studio");
                root.Sets.Activate("velvet");
                Assert.IsFalse(station.isPlaying, "Returning to a player already at the piano is quiet");
            }
            finally { root.enabled = true; }
        }
    }
}
