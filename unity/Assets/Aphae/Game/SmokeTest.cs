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
    ///   member, a confession close-up, the Set Gallery, every later playable
    ///   place, Settings, Sound, FPS, and Quit, saving real player screenshots
    ///   to [folder]. Each place after the Studio is the next one O opens, run
    ///   at 3x for --place-seconds= (default 20). The test office is passed
    ///   through and not checked. Other looks are checked for meshes only, and
    ///   the player's look is put back in memory. The deadline moves forward at
    ///   each step and place, so a stuck check quits with code 1 within a few
    ///   minutes. Leaves saved player settings
    ///   untouched and exits non-zero if any check fails.
    /// Does nothing unless one of those flags is passed on the command line.
    /// </summary>
    public sealed class SmokeTest : MonoBehaviour
    {
        public const string Flag = "--smoke-test";
        public const string BuildCheckFlag = "--build-check";

        // VisitPlaces stops after this many switches.
        const int MaxPlaceHops = 32;
        // A live step moves this forward. A stuck check quits after three minutes.
        const float DeadlineSlack = 180f;
        static float _checkDeadlineAt = -1f;
        static float _checkDeadlineSeconds;
        static string _checkDeadlineStep;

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

        void Update()
        {
            if (_checkDeadlineAt < 0f || Time.realtimeSinceStartup < _checkDeadlineAt)
                return;
            StopAllCoroutines();
            QuitFailed(
                "the check passed its deadline of " +
                _checkDeadlineSeconds.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + "s");
        }

        static void MoveDeadline(string step)
        {
            MoveDeadline();
            if (step == _checkDeadlineStep)
                return;
            _checkDeadlineStep = step;
            Debug.Log(
                "[check] deadline step=" + step + " +" +
                DeadlineSlack.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + "s");
        }

        static void MoveDeadline()
        {
            _checkDeadlineSeconds = DeadlineSlack;
            _checkDeadlineAt = Time.realtimeSinceStartup + DeadlineSlack;
        }

        static void ClearDeadline()
        {
            _checkDeadlineAt = -1f;
            _checkDeadlineStep = null;
        }

        static void QuitFailed(string message)
        {
            ClearDeadline();
            Debug.LogError("[check] FAIL: " + message);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(1);
#endif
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
            MoveDeadline("start");
            try
            {
                Directory.CreateDirectory(folder);
            }
            catch (System.Exception ex)
            {
                QuitFailed("output folder was not made: " + ex.Message);
                yield break;
            }
            string tag = ValueArgument("--tag=", $"{Screen.width}x{Screen.height}");
            float soakSeconds = FloatArgument("--soak-seconds=", 20f);
            float confessionTimeout = FloatArgument("--confession-timeout=", 90f);
            float placeSeconds = FloatArgument("--place-seconds=", 20f);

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

            void CheckPresentation(string placeId)
            {
                int renderers = 0, missingMesh = 0, missingMaterial = 0, errorShader = 0;
                string meshSample = "", materialSample = "", shaderSample = "";
                foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                        continue;
                    bool skinned = renderer is SkinnedMeshRenderer;
                    if (!skinned && !(renderer is MeshRenderer))
                        continue;
                    renderers++;
                    Mesh mesh = skinned
                        ? ((SkinnedMeshRenderer)renderer).sharedMesh
                        : (renderer.GetComponent<MeshFilter>() != null ? renderer.GetComponent<MeshFilter>().sharedMesh : null);
                    if (mesh == null)
                    {
                        missingMesh++;
                        if (meshSample.Length == 0)
                            meshSample = renderer.name;
                    }
                    var materials = renderer.sharedMaterials;
                    if (materials == null || materials.Length == 0)
                    {
                        missingMaterial++;
                        if (materialSample.Length == 0)
                            materialSample = renderer.name;
                        continue;
                    }
                    for (int m = 0; m < materials.Length; m++)
                    {
                        var mat = materials[m];
                        if (mat == null)
                        {
                            missingMaterial++;
                            if (materialSample.Length == 0)
                                materialSample = renderer.name;
                            continue;
                        }
                        string shaderName = mat.shader != null ? mat.shader.name : "";
                        bool unsupported = mat.shader != null && !mat.shader.isSupported;
                        if (mat.shader == null || shaderName.Length == 0 || shaderName == "Hidden/InternalErrorShader" || unsupported)
                        {
                            errorShader++;
                            if (shaderSample.Length == 0)
                                shaderSample = renderer.name + "/" + mat.name;
                        }
                    }
                }
                Debug.Log(
                    $"[check] presentation place={placeId} renderers={renderers} missingMesh={missingMesh} " +
                    $"missingMaterial={missingMaterial} errorShader={errorShader}");
                if (missingMesh > 0)
                    Fail(placeId + " has " + missingMesh + " renderer(s) with no mesh (e.g. " + meshSample + ")");
                if (missingMaterial > 0)
                    Fail(placeId + " has " + missingMaterial + " renderer(s) with no material (e.g. " + materialSample + ")");
                if (errorShader > 0)
                    Fail(placeId + " has " + errorShader + " material(s) with a missing or unsupported shader (e.g. " + shaderSample + ")");
            }

            IEnumerator VisitPlaces()
            {
                var closeUp = root.CloseUp;
                var previousMode = closeUp != null ? closeUp.Mode : ConfessionCamera.Never;
                if (closeUp != null)
                {
                    closeUp.Mode = ConfessionCamera.Never;
                    closeUp.Leave();
                }
                MoveDeadline("places");
                Debug.Log($"[check] places start from={root.Sets.ActiveSetId} seconds={placeSeconds:F0} speed=3");
                int visits = 0;
                for (int hop = 0; hop < MaxPlaceHops; hop++)
                {
                    string before = root.Sets.ActiveSetId;
                    if (!TryToggle())
                        break;
                    yield return null;
                    if (root.Sets.IsOffice)
                    {
                        Debug.Log("[check] places reached office; switching back");
                        if (!TryToggle())
                            break;
                        yield return null;
                        break;
                    }
                    if (root.Sets.ActiveSetId == before)
                    {
                        Fail("place did not open from '" + before + "'");
                        break;
                    }
                    visits++;
                    string opened = root.Sets.ActiveSetId;
                    yield return SoakPlace(opened);
                    yield return CheckOtherLooks(opened);
                }
                if (visits == 0)
                    Fail("no place was visited");
                if (closeUp != null)
                    closeUp.Mode = previousMode;
                if (root.Sets.ActiveSetId != PlayableSetController.DefaultSetId)
                    Fail("build check ended in '" + root.Sets.ActiveSetId + "', expected '" + PlayableSetController.DefaultSetId + "'");
                else
                    Debug.Log("[check] places done back in " + root.Sets.ActiveSetId);

                bool TryToggle()
                {
                    string from = root.Sets.ActiveSetId;
                    try
                    {
                        root.Sets.Toggle();
                        return true;
                    }
                    catch (System.Exception ex)
                    {
                        Fail("place did not open from '" + from + "': " + ex.Message);
                        return false;
                    }
                }
            }

            IEnumerator SoakPlace(string placeId)
            {
                MoveDeadline("place " + placeId);
                var sim = root.ActiveSim;
                if (sim == null || sim.Clock == null || sim.Conversations == null)
                {
                    Fail(placeId + " has no live simulation");
                    CheckPresentation(placeId);
                    yield break;
                }
                sim.Clock.SetSpeed(3);
                var views = new List<AgentView>(root.AgentViews);
                var origin = new Vector3[views.Count];
                var farthest = new float[views.Count];
                for (int i = 0; i < views.Count; i++)
                    origin[i] = views[i].transform.position;
                int lines = 0;
                void OnLine(Conversation conversation, AgentSim speaker, AgentSim other, string line, string tone, string mood)
                {
                    lines++;
                }
                void NoteMovement()
                {
                    for (int i = 0; i < views.Count; i++)
                    {
                        if (views[i] == null)
                            continue;
                        float d = Vector3.Distance(origin[i], views[i].transform.position);
                        if (d > farthest[i])
                            farthest[i] = d;
                    }
                }
                sim.Conversations.LineSpoken += OnLine;
                yield return new WaitForSecondsRealtime(0.3f);
                string fileId = placeId.Replace('/', '_').Replace(' ', '_');
                yield return Capture(folder, "07-" + fileId + "-open-" + tag + ".png");
                CheckPresentation(placeId);
                float started = Time.realtimeSinceStartup;
                bool halfway = false;
                while (Time.realtimeSinceStartup - started < placeSeconds)
                {
                    MoveDeadline();
                    NoteMovement();
                    if (!halfway && Time.realtimeSinceStartup - started >= placeSeconds * 0.5f)
                    {
                        halfway = true;
                        yield return Capture(folder, "07-" + fileId + "-mid-" + tag + ".png");
                        continue;
                    }
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                NoteMovement();
                yield return Capture(folder, "07-" + fileId + "-end-" + tag + ".png");
                NoteMovement();
                sim.Conversations.LineSpoken -= OnLine;
                float maxMoved = 0f;
                var moved = new System.Text.StringBuilder();
                for (int i = 0; i < views.Count; i++)
                {
                    if (farthest[i] > maxMoved)
                        maxMoved = farthest[i];
                    if (moved.Length > 0)
                        moved.Append(' ');
                    string name = views[i] != null && views[i].Agent != null ? views[i].Agent.Name : "?";
                    moved.Append(name).Append('=').Append(farthest[i].ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).Append('m');
                }
                Debug.Log($"[check] place id={placeId} lines={lines} people={views.Count} maxMoved={maxMoved:F2}m {moved}");
                if (views.Count == 0)
                    Fail(placeId + " has nobody in it");
                if (lines == 0)
                    Fail("nobody spoke in " + placeId);
                if (maxMoved < 0.1f)
                    Fail("nobody moved in " + placeId);
            }

            // The soak above is the look the place opened in. Other looks are meshes and materials only.
            IEnumerator CheckOtherLooks(string placeId)
            {
                MoveDeadline();
                string soakedLook = root.Sets.CurrentLookName;
                var looks = root.Sets.ActiveDefinition != null ? root.Sets.ActiveDefinition.supportedLooks : null;
                if (looks == null || looks.Length == 0)
                    yield break;
                string meshes = "";
                foreach (string look in looks)
                {
                    if (look == soakedLook)
                        continue;
                    if (meshes.Length > 0)
                        meshes += " ";
                    meshes += look;
                }
                Debug.Log($"[check] looks place={placeId} checked={soakedLook} meshes={(meshes.Length > 0 ? meshes : "none")}");
                if (meshes.Length == 0)
                    yield break;
                foreach (string look in looks)
                {
                    if (look == soakedLook)
                        continue;
                    try
                    {
                        root.Sets.PreviewLook(look);
                    }
                    catch (System.Exception ex)
                    {
                        Fail(placeId + " look '" + look + "' did not apply: " + ex.Message);
                        break;
                    }
                    if (root.Sets.CurrentLookName != look)
                    {
                        Fail(placeId + " look '" + look + "' did not apply");
                        continue;
                    }
                    yield return null;
                    CheckPresentation(placeId + " " + look);
                }
                try
                {
                    root.Sets.PreviewLook(soakedLook);
                }
                catch (System.Exception ex)
                {
                    Fail(placeId + " could not put look '" + soakedLook + "' back: " + ex.Message);
                }
                yield return null;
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
            MoveDeadline("title");
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Capture(folder, $"01-title-{tag}.png");
            Debug.Log($"[check] title visible={root.Shell.TitleVisible} set={root.Sets.ActiveSetId} text={root.Shell.TitleText}");
            if (!root.Shell.TitleVisible)
                Fail("Title screen was not visible at startup");
            if (root.Sets.ActiveSetId != PlayableSetController.DefaultSetId)
                Fail($"Expected default set '{PlayableSetController.DefaultSetId}', got '{root.Sets.ActiveSetId}'");

            // 2. Live Studio soak + FPS measurement at 1x, then speed up to verify dialogue, movement & confessions
            MoveDeadline("studio");
            root.Loop.StartRun();
            yield return new WaitForSecondsRealtime(1.5f);
            CheckPresentation(root.Sets.ActiveSetId);
            yield return CheckOtherLooks(root.Sets.ActiveSetId);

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
                MoveDeadline();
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
                MoveDeadline();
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
            MoveDeadline("follow");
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
            MoveDeadline("confession");
            var prevConfessionMode = root.CloseUp.Mode;
            root.CloseUp.Mode = ConfessionCamera.Always;
            sim.Clock.SetSpeed(3);
            float waitStart = Time.realtimeSinceStartup;
            bool gotCloseUp = false;
            while (Time.realtimeSinceStartup - waitStart < confessionTimeout)
            {
                MoveDeadline();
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
            MoveDeadline("gallery");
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

            // 6. Every later playable place, in the same order O switches through.
            yield return VisitPlaces();

            // 7. Pause + Settings + Audio controls (in-memory only; PersistSettings is false)
            MoveDeadline("settings");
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

            ClearDeadline();
            Application.logMessageReceived -= OnLog;

            // 8. Quit (non-zero exit if any check or runtime log failed)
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
