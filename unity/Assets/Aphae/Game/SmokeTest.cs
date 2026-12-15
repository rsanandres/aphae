using System.Collections;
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
    ///   and Quit, saving real player screenshots to [folder].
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

            var audioListener = FindFirstObjectByType<AudioListener>();
            var audio = root.Audio;
            Debug.Log(
                $"[check] version={Application.version} company={Application.companyName} product={Application.productName} " +
                $"id={Application.identifier} screen={Screen.width}x{Screen.height} gpu={SystemInfo.graphicsDeviceName}");
            Debug.Log(
                $"[check] audio listener={(audioListener != null && audioListener.enabled)} " +
                $"bedPlaying={audio.Bed.isPlaying} bedClip={audio.Bed.clip != null} " +
                $"murmurPlaying={audio.MurmurSource.isPlaying} murmurClip={audio.MurmurSource.clip != null} " +
                $"musicVol={audio.MusicVolume:F2} sfxVol={audio.SfxVolume:F2}");

            // 1. Title screen
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Capture(folder, $"01-title-{tag}.png");
            Debug.Log($"[check] title visible={root.Shell.TitleVisible} set={root.Sets.ActiveSetId} text={root.Shell.TitleText}");

            // 2. Live Studio soak + FPS measurement at 1x, then speed up to verify dialogue & confessions
            root.Loop.StartRun();
            yield return new WaitForSecondsRealtime(1.5f);

            var sim = root.ActiveSim;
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

            // Speed up to 3x (max speed) for remaining soak so we see live conversations, dialogue bubbles, and movement.
            sim.Clock.SetSpeed(3);
            float soakStart = Time.realtimeSinceStartup;
            float remainingSoak = Mathf.Max(8f, soakSeconds - fpsWindow);
            bool capturedStudioWithLine = false;
            while (Time.realtimeSinceStartup - soakStart < remainingSoak)
            {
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
                $"lines={linesSpoken} whispers={whispers} confessions={confessions}");

            // 3. Follow a cast member (prefer one currently walking so movement is visible) and check Inspector
            sim.Clock.SetSpeed(1);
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
            root.Selection.Deselect();
            yield return new WaitForSecondsRealtime(0.4f);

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
                Debug.LogWarning($"[check] confession did not trigger within {confessionTimeout:F0}s");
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
            }
            else
            {
                Debug.LogError("[check] SetGallery not found");
            }

            // 6. Pause + Settings + Audio controls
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
            root.Shell.MusicSlider.value = origMusic;
            root.Shell.SfxSlider.value = origSfx;
            root.Shell.BackButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log($"[check] pause visible={root.Shell.PauseVisible}");

            // 7. Quit via real Quit button
            Debug.Log("[check] quit invoking QuitButton");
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
