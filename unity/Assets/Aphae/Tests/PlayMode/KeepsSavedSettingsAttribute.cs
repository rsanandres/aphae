using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    /// <summary>
    /// Puts the game's saved settings back after each test of a class. It
    /// reads them before the first setup and puts them back after the last
    /// teardown, also when the test fails. An Editor keeps these settings per
    /// project name, so every copy of the project on a Mac shares them: a test
    /// that leaves one behind changes the next test and any Editor someone has open.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class KeepsSavedSettingsAttribute : NUnitAttribute, IOuterUnityTestAction
    {
        SavedSettings _before;

        public IEnumerator BeforeTest(ITest test)
        {
            _before = new SavedSettings();
            yield break;
        }

        public IEnumerator AfterTest(ITest test)
        {
            _before.PutBack();
            yield break;
        }
    }

    /// <summary>What was saved at one moment, and what was not saved at all.</summary>
    public sealed class SavedSettings
    {
        /// <summary>Everything the game saves with PlayerPrefs, and the look of each playable set on top of that.</summary>
        static readonly string[] Ints = { "aphae.look", "aphae.confession_camera", "aphae.ambience.muted" };
        static readonly string[] Floats = { "aphae.volume.music", "aphae.volume.sfx" };

        readonly List<Action> _putBack = new List<Action>();

        public SavedSettings()
        {
            foreach (string key in Ints)
                Keep(key, PlayerPrefs.GetInt(key), PlayerPrefs.SetInt);
            foreach (string key in Floats)
                Keep(key, PlayerPrefs.GetFloat(key), PlayerPrefs.SetFloat);
            foreach (var set in Resources.LoadAll<TextAsset>("Data/sets"))
                Keep("aphae.look." + set.name, PlayerPrefs.GetString("aphae.look." + set.name), PlayerPrefs.SetString);
        }

        void Keep<T>(string key, T value, Action<string, T> save)
        {
            if (PlayerPrefs.HasKey(key))
                _putBack.Add(() => save(key, value));
            else
                _putBack.Add(() => PlayerPrefs.DeleteKey(key));
        }

        public void PutBack()
        {
            foreach (var one in _putBack)
                one();
            PlayerPrefs.Save();
        }
    }
}
