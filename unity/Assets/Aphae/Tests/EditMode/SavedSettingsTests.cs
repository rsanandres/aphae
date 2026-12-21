using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>The tests share their saved settings with every open Editor of this project, so they must leave them alone.</summary>
    [KeepsSavedSettings]
    public class SavedSettingsTests
    {
        static readonly string[] Keys =
        {
            "aphae.look", "aphae.confession_camera", "aphae.volume.music", "aphae.volume.sfx", "aphae.ambience.muted",
            "aphae.look.studio", "aphae.look.velvet", "aphae.look.arcade", "aphae.look.pool", "aphae.look.story_room",
        };

        [Test]
        public void WhatWasSavedComesBackAndWhatWasNotIsNotSaved()
        {
            foreach (string key in Keys)
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.SetInt("aphae.look", 1);
            PlayerPrefs.SetFloat("aphae.volume.sfx", 0.25f);
            PlayerPrefs.SetString("aphae.look.velvet", "Paper");
            var before = new SavedSettings();

            using (var stage = new TestStage())
                stage.Styles.Apply(2);
            Assert.AreEqual(2, PlayerPrefs.GetInt("aphae.look"), "putting a look on saves it");
            PlayerPrefs.SetInt("aphae.ambience.muted", 1);
            PlayerPrefs.SetInt("aphae.confession_camera", 2);
            PlayerPrefs.SetFloat("aphae.volume.music", 0.1f);
            PlayerPrefs.SetFloat("aphae.volume.sfx", 0.1f);
            PlayerPrefs.SetString("aphae.look.velvet", "Night");
            PlayerPrefs.SetString("aphae.look.studio", "Paper");
            PlayerPrefs.SetString("aphae.look.arcade", "Paper");

            before.PutBack();
            Assert.AreEqual(1, PlayerPrefs.GetInt("aphae.look"));
            Assert.AreEqual(0.25f, PlayerPrefs.GetFloat("aphae.volume.sfx"));
            Assert.AreEqual("Paper", PlayerPrefs.GetString("aphae.look.velvet"));
            CollectionAssert.AreEquivalent(new[] { "aphae.look", "aphae.volume.sfx", "aphae.look.velvet" }, Keys.Where(PlayerPrefs.HasKey));
        }

        /// <summary>Loading the scene puts a look on, so every Play Mode test saves one. Here it is the classes that build a stage or the sound.</summary>
        [Test]
        public void EveryClassThatCanChangeASettingPutsItBack()
        {
            foreach (string folder in new[] { "PlayMode", "EditMode" })
            {
                int kept = 0;
                foreach (string path in Directory.GetFiles(Path.Combine(Application.dataPath, "Aphae/Tests", folder), "*.cs"))
                {
                    string code = File.ReadAllText(path);
                    if (!Regex.IsMatch(code, @"\[(Unity)?Test\b"))
                        continue;
                    if (folder == "EditMode" && !Regex.IsMatch(code, @"new TestStage\(|StyleManager\.Create|AudioDirector\.Create|PlayerPrefs\.(Set|Delete)"))
                        continue;
                    string name = Path.GetFileNameWithoutExtension(path);
                    var type = (folder == "PlayMode" ? typeof(SavedSettings) : typeof(SavedSettingsTests)).Assembly.GetType("Aphae.Tests." + name);
                    Assert.IsNotNull(type, name);
                    Assert.IsTrue(Attribute.IsDefined(type, typeof(KeepsSavedSettingsAttribute)), name + " needs [KeepsSavedSettings]");
                    kept++;
                }
                Assert.Greater(kept, 5, folder);
            }
        }
    }
}
