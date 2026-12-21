using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Started with --save-check folder, twice, against a player build. The
    /// first time it has no save: it goes to every place, plays into an
    /// episode, saves every second, writes down how long the frames were, and
    /// quits in the middle. The second time it presses Continue, compares what
    /// was loaded with the file byte for byte, plays on and quits. The exit
    /// code is 1 if anything was wrong. The save is in the folder, never the player's.
    /// Add --check-legacy to require a fixture and compare after migration.
    /// </summary>
    public sealed class SaveSelfCheck : MonoBehaviour
    {
        public const string Flag = "--save-check";
        const float PlaceSeconds = 4f, EpisodeSeconds = 60f, AfterSeconds = 8f;

        static bool s_continued;

        GameRoot _root;
        string _folder;

        public static void BeginIfAsked(GameRoot root)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Flag);
            if (at < 0 || at + 1 >= args.Length)
                return;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var check = root.gameObject.AddComponent<SaveSelfCheck>();
            check._root = root;
            check._folder = args[at + 1];
            Directory.CreateDirectory(check._folder);
            if (!s_continued && root.Saves.Game == null && args.Contains("--check-legacy"))
            {
                check.Log("no readable fixture");
                Application.Quit(1);
                return;
            }
            if (s_continued)
                check.StartCoroutine(check.AfterContinue(check.SameAsTheFile())); // nothing has been stepped yet
            else
                check.StartCoroutine(root.Saves.Game == null ? check.FirstTime() : check.SecondTime());
        }

        void Log(string text) => Debug.Log("[save-check] " + text);

        bool SameAsTheFile()
        {
            byte[] file = File.ReadAllBytes(Path.Combine(_root.Saves.File.Folder, SaveFile.Name));
            byte[] now = SavedGame.Write(_root.Sets.ActiveSetId, _root.RunSeed, _root.Sets.Visited(), _root.Episode.Episode);
            Log($"loaded {now.Length} bytes, the file has {file.Length}");
            if (Environment.GetCommandLineArgs().Contains("--check-legacy"))
            {
                var old = SavedGame.Read(file);
                if (old.StartFresh.Count != 0) return false;
                file = SavedGame.Write(old.Place, old.RunSeed, old.Places, old.Episode);
                Log($"expected {file.Length} bytes after migration, no places reset");
            }
            return now.SequenceEqual(file);
        }

        IEnumerator FirstTime()
        {
            Log($"no save in {_root.Saves.File.Folder}");
            yield return new WaitForSecondsRealtime(2f);
            yield return Picture("title-without");
            foreach (string place in new[] { "velvet", "arcade", "pool", "story_room", SavedGame.TestOffice })
            {
                _root.Sets.Activate(place);
                yield return new WaitForSecondsRealtime(PlaceSeconds);
            }
            _root.Episode.Begin();
            var with = new List<float>();
            var without = new List<float>();
            var gathering = new List<double>();
            float until = Time.realtimeSinceStartup + EpisodeSeconds, next = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until)
            {
                if (_root.Episode.CardUp)
                {
                    if (_root.Episode.Cards.Ready)
                        _root.Episode.Cards.Buttons[0].onClick.Invoke();
                }
                else if (_root.ActiveSim.Clock.CurrentSpeed < 3f)
                {
                    _root.ActiveSim.Clock.SetSpeed(3);
                }
                bool saves = Time.realtimeSinceStartup >= next && !_root.Episode.CardUp;
                if (saves)
                {
                    next += 1f;
                    _root.Saves.Save();
                    gathering.Add(_root.Saves.LastMilliseconds);
                }
                yield return null;
                if (Time.realtimeSinceStartup > until - EpisodeSeconds + 5f && !_root.Episode.CardUp)
                    (saves ? with : without).Add(Time.unscaledDeltaTime * 1000f);
            }
            Log($"places {_root.Sets.Visited().Count}, episode {_root.Episode.Running}, {_root.Saves.Written} saves written");
            Log($"frames with a save: {with.Count}, longest {with.Max():0.0} ms, middle {Middle(with):0.0} ms; without: {without.Count}, longest {without.Max():0.0} ms, middle {Middle(without):0.0} ms");
            Log($"putting a save together: longest {gathering.Max():0.00} ms, middle {Middle(gathering.ConvertAll(m => (float)m)):0.00} ms");
            yield return Picture("before-quitting");
            Log($"quitting at {_root.ActiveSim.Clock.TimeString}, broken {_root.Saves.Broken}");
            Application.Quit(_root.Saves.Broken ? 1 : 0);
        }

        static float Middle(List<float> all) => all.OrderBy(ms => ms).ElementAt(all.Count / 2);

        IEnumerator SecondTime()
        {
            yield return new WaitForSecondsRealtime(2f);
            Log("the title says: " + SaveLines.Left(_root.Saves.Game));
            yield return Picture("title-with");
            s_continued = true;
            _root.Shell.ContinueButton.onClick.Invoke();
        }

        IEnumerator AfterContinue(bool same)
        {
            Log("exactly what was saved: " + same);
            string from = _root.ActiveSim.Clock.TimeString;
            yield return new WaitForSecondsRealtime(1f);
            yield return Picture("continued");
            yield return new WaitForSecondsRealtime(AfterSeconds);
            Log($"went on from {from} to {_root.ActiveSim.Clock.TimeString}, episode {_root.Episode.Running}, places {_root.Sets.Visited().Count}, broken {_root.Saves.Broken}");
            Application.Quit(same && !_root.Saves.Broken ? 0 : 1);
        }

        IEnumerator Picture(string what)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, what + ".png"));
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }
}
