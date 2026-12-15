using System.Collections;
using System.Collections.Generic;
using System.IO;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Opt-in command-line checks run against a standalone player build:
    /// - --smoke-test [folder]: steps through the four office looks and quits.
    /// - --build-check [folder]: verifies Title, live Studio, following a cast
    ///   member, a confession close-up, the Set Gallery, Settings, Sound, FPS,
    ///   and Quit, saving real player screenshots to [folder]. Leaves saved
    ///   player settings untouched and exits non-zero if any check fails.
    /// Does nothing unless one of those flags is passed on the command line.
    /// </summary>
    public sealed class SmokeTest : MonoBehaviour
    {
        public const string Flag = "--smoke-test";
        public const string BuildCheckFlag = "--build-check";

        /// <summary>The output folder if --smoke-test is on the command line, else null.</summary>
        public static string RequestedFolder() => FolderArgument(Flag, "smoke");

        /// <summary>The output folder if --build-check is on the command line, else null.</summary>
        public static string RequestedBuildCheckFolder() => FolderArgument(BuildCheckFlag, "build-check");

        static string FolderArgument(string flag, string fallbackSubdir)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != flag)
                    continue;
                bool hasFolder = i + 1 < args.Length && !args[i + 1].StartsWith("-");
                return hasFolder ? args[i + 1] : Path.Combine(Application.persistentDataPath, fallbackSubdir);
            }
            return null;
        }

        static string ValueArgument(string prefix, string fallback)
        {
            foreach (string arg in System.Environment.GetCommandLineArgs())
            {
                if (arg.StartsWith(prefix))
                    return arg.Substring(prefix.Length);
            }
            return fallback;
        }

        static float FloatArgument(string prefix, float fallback)
        {
            string raw = ValueArgument(prefix, null);
            return raw != null && float.TryParse(raw, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float parsed)
                ? parsed
                : fallback;
        }

        public static void Begin(GameRoot root, string folder)
        {
            root.gameObject.AddComponent<SmokeTest>().StartCoroutine(Run(root, folder));
        }

        public static void BeginBuildCheck(GameRoot root, string folder)
        {
            // Sibling of GameRoot so SetGallery deactivating GameRoot does not pause the check.
            var host = new GameObject("BuildCheck");
            host.AddComponent<SmokeTest>().StartCoroutine(RunBuildCheck(root, folder));
        }

        static IEnumerator Run(GameRoot root, string folder)
        {
            Directory.CreateDirectory(folder);
            yield return new WaitForSecondsRealtime(1f);
            for (int i = 0; i < root.Styles.Presets.Count; i++)
            {
                root.Styles.Apply(i);
                yield return new WaitForSecondsRealtime(0.8f);
                string file = Path.Combine(folder, $"look-{i + 1}.png");
                ScreenCapture.CaptureScreenshot(file);
                yield return new WaitForSecondsRealtime(0.4f);
                Debug.Log($"[smoke] {root.Styles.Current.Name}: parts={root.Styles.Parts.Count} saved={file}");
            }
            Debug.Log("[smoke] done");
            Application.Quit(0);
        }

        static IEnumerator RunBuildCheck(GameRoot root, string folder)
        {
            Directory.CreateDirectory(folder);
            string tag = ValueArgument("--tag=", $"{Screen.width}x{Screen.height}");
            float soakSeconds = FloatArgument("--soak-seconds=", 20f);
            float confessionTimeout = FloatArgument("--confession-timeout=", 90f);

            var failures = new List<string>();
            void Fail(string message)
            {
                failures.Add(message);
                Debug.LogError("[check] FAIL: " + message);
            }

            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type != LogType.Error && type != LogType.Assert && type != LogType.Exception)
                    return;
                if (condition != null && condition.StartsWith("[check] FAIL:"))
                    return;
                failures.Add($"{type}: {condition}");
            }

            Application.logMessageReceived += OnLog;

            // Keep temporary check overrides in memory only so PlayerPrefs stays untouched even if killed mid-run.
            var audio = root.Audio;
            if (audio != null)
                audio.PersistSettings = false;
            if (root.CloseUp != null)
                root.CloseUp.PersistSettings = false;

            var audioListener = FindFirstObjectByType<AudioListener>();
            bool listenerOk = audioListener != null && audioListener.enabled;
            bool audioOk = audio != null && audio.Bed != null && audio.MurmurSource != null &&
                audio.Bed.isPlaying && audio.Bed.clip != null &&
                audio.MurmurSource.isPlaying && audio.MurmurSource.clip != null;

            Debug.Log(
                $"[check] version={Application.version} company={Application.companyName} product={Application.productName} " +
                $"id={Application.identifier} screen={Screen.width}x{Screen.height} gpu={SystemInfo.graphicsDeviceName}");
            Debug.Log(
                $"[check] audio listener={listenerOk} " +
                $"bedPlaying={audio != null && audio.Bed != null && audio.Bed.isPlaying} " +
                $"bedClip={audio != null && audio.Bed != null && audio.Bed.clip != null} " +
                $"murmurPlaying={audio != null && audio.MurmurSource != null && audio.MurmurSource.isPlaying} " +
                $"murmurClip={audio != null && audio.MurmurSource != null && audio.MurmurSource.clip != null} " +
                $"musicVol={(audio != null ? audio.MusicVolume : 0f):F2} sfxVol={(audio != null ? audio.SfxVolume : 0f):F2}");

            if (string.IsNullOrWhiteSpace(Application.version))
                Fail("Application.version is empty");
            if (!listenerOk)
                Fail("AudioListener is missing or disabled");
            if (!audioOk)
                Fail("AudioDirector bed or murmur source is not initialized and playing");

            // 1. Title screen
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Capture(folder, $"01-title-{tag}.png");
            Debug.Log($"[check] title visible={root.Shell.TitleVisible} set={root.Sets.ActiveSetId} text={root.Shell.TitleText}");
            if (!root.Shell.TitleVisible)
                Fail("Title screen was not visible at startup");
            if (root.Sets.ActiveSetId != PlayableSetController.DefaultSetId)
                Fail($"Expected default set '{PlayableSetController.DefaultSetId}', got '{root.Sets.ActiveSetId}'");

            // 2. Live Studio soak + FPS measurement at 1x, then speed up to verify dialogue, movement & confessions
            root.Loop.StartRun();
            yield return new WaitForSecondsRealtime(1.5f);

            var sim = root.ActiveSim;
            var initialPositions = new Vector3[root.AgentViews.Count];
            for (int i = 0; i < root.AgentViews.Count; i++)
                initialPositions[i] = root.AgentViews[i].transform.position;

            int linesSpoken = 0;
            int whispers = 0;
            int confessions = 0;
            string sampleLine = "";
            sim.Conversations.LineSpoken += (_, speaker, _, line, _, _) =>
            {
                linesSpoken++;
                sampleLine = $"{speaker.Name}: {line}";
            };
            sim.Secrets.Whispered += (_, _, _) => whispers++;
            sim.Secrets.ConfessionStarted += _ => confessions++;

            // Measure live 1x FPS in Studio over the first part of the soak.
            float fpsWindow = Mathf.Min(15f, soakSeconds);
            float t0 = Time.realtimeSinceStartup;
            int frames = 0;
            float minDt = float.MaxValue;
            float maxDt = 0f;
            while (Time.realtimeSinceStartup - t0 < fpsWindow)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime;
                if (dt > 0f)
                {
                    frames++;
                    if (dt < minDt) minDt = dt;
                    if (dt > maxDt) maxDt = dt;
                }
            }
            float elapsed = Time.realtimeSinceStartup - t0;
            float fps = elapsed > 0f ? frames / elapsed : 0f;
            Debug.Log(
                $"[check] fps avg={fps:F1} frames={frames} wall={elapsed:F2}s " +
                $"minDt={minDt * 1000f:F2}ms maxDt={maxDt * 1000f:F2}ms");
            if (frames == 0)
                Fail("No frames rendered during Studio FPS window");

            // Speed up to 3x (max speed) for remaining soak so we see live conversations, dialogue bubbles, and movement.
            sim.Clock.SetSpeed(3);
            float soakStart = Time.realtimeSinceStartup;
            float remainingSoak = Mathf.Max(8f, soakSeconds - fpsWindow);
            bool capturedStudioWithLine = false;
            float maxCastMoved = 0f;
            while (Time.realtimeSinceStartup - soakStart < remainingSoak)
            {
                for (int i = 0; i < root.AgentViews.Count && i < initialPositions.Length; i++)
                {
                    float d = Vector3.Distance(initialPositions[i], root.AgentViews[i].transform.position);
                    if (d > maxCastMoved)
                        maxCastMoved = d;
                }
                if (!capturedStudioWithLine && linesSpoken > 0)
                {
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Capture(folder, $"02-studio-{tag}.png");
                    capturedStudioWithLine = true;
                    Debug.Log($"[check] studio captured with dialogue lines={linesSpoken} sample=\"{sampleLine}\"");
                }
                yield return new WaitForSecondsRealtime(0.5f);
            }
            if (!capturedStudioWithLine)
                yield return Capture(folder, $"02-studio-{tag}.png");
            Debug.Log(
                $"[check] studio soak done clock={sim.Clock.TimeString} day={sim.Clock.Day} " +
                $"lines={linesSpoken} whispers={whispers} confessions={confessions} maxCastMoved={maxCastMoved:F2}m");
            if (linesSpoken == 0)
                Fail("No dialogue lines spoken during Studio soak");
            if (maxCastMoved < 0.1f)
                Fail("No cast member moved during Studio soak");

            // 3. Follow a cast member (prefer one currently walking so movement is visible) and check Inspector
            sim.Clock.SetSpeed(1);
            if (root.AgentViews.Count == 0)
            {
                Fail("No AgentViews found in Studio");
            }
            else
            {
                var target = root.AgentViews[0];
                foreach (var view in root.AgentViews)
                {
                    if (view.Agent.State == AgentState.Walking)
                    {
                        target = view;
                        break;
                    }
                }
                Vector3 startPos = target.transform.position;
                root.Selection.Select(target);
                yield return new WaitForSecondsRealtime(3.0f);
                float moved = Vector3.Distance(startPos, target.transform.position);
                yield return Capture(folder, $"03-follow-{tag}.png");
                Debug.Log(
                    $"[check] follow agent={target.Agent.Name} selected={root.Selection.Selected == target} " +
                    $"inspectorVisible={root.Inspector.Visible} state=\"{root.Inspector.StateText}\" moved={moved:F2}m");
                if (root.Selection.Selected != target)
                    Fail("Agent selection did not stick");
                if (!root.Inspector.Visible)
                    Fail("AgentInspector did not open when following an agent");
                if (string.IsNullOrEmpty(root.Inspector.StateText))
                    Fail("AgentInspector state text was empty");
                root.Selection.Deselect();
                yield return new WaitForSecondsRealtime(0.4f);
            }

            // 4. Confession close-up (wait for a real cast member to enter the booth and speak)
            var prevConfessionMode = root.CloseUp.Mode;
            root.CloseUp.Mode = ConfessionCamera.Always;
            sim.Clock.SetSpeed(3);
            float waitStart = Time.realtimeSinceStartup;
            bool gotCloseUp = false;
            while (Time.realtimeSinceStartup - waitStart < confessionTimeout)
            {
                if (root.CloseUp.Active && root.CloseUp.Overlay.CaptionVisible)
                {
                    sim.Clock.SetSpeed(1);
                    yield return new WaitForSecondsRealtime(0.5f);
                    if (root.CloseUp.Active)
                    {
                        yield return Capture(folder, $"04-confession-closeup-{tag}.png");
                        Debug.Log(
                            $"[check] confession active=True subject={root.CloseUp.Subject?.Agent.Name} " +
                            $"caption=\"{root.CloseUp.Overlay.LineText}\"");
                        gotCloseUp = true;
                        break;
                    }
                    sim.Clock.SetSpeed(3);
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
            if (!gotCloseUp)
                Fail($"Confession close-up did not trigger within {confessionTimeout:F0}s");
            root.CloseUp.Leave();
            root.CloseUp.Mode = prevConfessionMode;
            sim.Clock.SetSpeed(1);
            yield return new WaitForSecondsRealtime(0.5f);

            // 5. Set Gallery (Studio -> Velvet -> Velvet Paper -> return to Studio)
            var gallery = FindFirstObjectByType<SetGallery>();
            if (gallery != null)
            {
                gallery.Next(); // Studio
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Capture(folder, $"05a-gallery-studio-{tag}.png");
                gallery.Next(); // Velvet
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Capture(folder, $"05b-gallery-velvet-{tag}.png");
                gallery.ToggleLook(); // Velvet Paper
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Capture(folder, $"05c-gallery-velvet-paper-{tag}.png");
                gallery.ReturnToOffice();
                yield return new WaitForSecondsRealtime(0.8f);
                Debug.Log($"[check] gallery cycled ok activeSet={root.Sets.ActiveSetId} bedPlaying={audio.Bed.isPlaying}");
                if (root.Sets.ActiveSetId != PlayableSetController.DefaultSetId)
                    Fail($"Expected activeSet '{PlayableSetController.DefaultSetId}' after gallery, got '{root.Sets.ActiveSetId}'");
                if (!audio.Bed.isPlaying)
                    Fail("Ambient bed audio did not resume after leaving SetGallery");
            }
            else
            {
                Fail("SetGallery not found");
            }

            // 6. Pause + Settings + Audio controls (in-memory only; PersistSettings is false)
            root.Loop.Pause();
            yield return new WaitForSecondsRealtime(0.5f);
            int playedBefore = audio.PlayedCount;
            root.Shell.SettingsButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.5f);
            float origMusic = root.Shell.MusicSlider.value;
            float origSfx = root.Shell.SfxSlider.value;
            root.Shell.MusicSlider.value = 0.5f;
            root.Shell.SfxSlider.value = 0.6f;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Capture(folder, $"06-settings-{tag}.png");
            Debug.Log(
                $"[check] settings visible={root.Shell.SettingsVisible} musicVol={audio.MusicVolume:F2} " +
                $"sfxVol={audio.SfxVolume:F2} playedBefore={playedBefore} playedAfter={audio.PlayedCount}");
            if (!root.Shell.SettingsVisible)
                Fail("Settings panel did not open");
            if (!Mathf.Approximately(audio.MusicVolume, 0.5f) || !Mathf.Approximately(audio.SfxVolume, 0.6f))
                Fail($"Audio sliders did not update AudioDirector volumes (music={audio.MusicVolume:F2}, sfx={audio.SfxVolume:F2})");
            if (audio.PlayedCount <= playedBefore)
                Fail("Settings button click did not play UI click sound");
            root.Shell.MusicSlider.value = origMusic;
            root.Shell.SfxSlider.value = origSfx;
            root.Shell.BackButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log($"[check] pause visible={root.Shell.PauseVisible}");
            if (!root.Shell.PauseVisible)
                Fail("Pause menu did not return after clicking Back in Settings");

            Application.logMessageReceived -= OnLog;

            // 7. Quit (non-zero exit if any check or runtime log failed)
            if (failures.Count > 0)
            {
                Debug.LogError($"[check] FAILED ({failures.Count}): {string.Join("; ", failures)}");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit(1);
#endif
                yield break;
            }

            Debug.Log("[check] PASSED; invoking QuitButton");
            root.Shell.QuitButton.onClick.Invoke();
        }

        static IEnumerator Capture(string folder, string filename)
        {
            string path = Path.Combine(folder, filename);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(0.4f);
        }
    }
}
