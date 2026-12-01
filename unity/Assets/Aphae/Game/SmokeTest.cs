using System.Collections;
using System.IO;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Started with the command-line flag --smoke-test [folder]: shows each
    /// look for a moment, saves a frame of it, then quits. Run against a
    /// player build, it proves every look's shaders made it into the build.
    /// </summary>
    public sealed class SmokeTest : MonoBehaviour
    {
        public const string Flag = "--smoke-test";

        /// <summary>The output folder if the flag is on the command line, else null.</summary>
        public static string RequestedFolder()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != Flag)
                    continue;
                bool hasFolder = i + 1 < args.Length && !args[i + 1].StartsWith("-");
                return hasFolder ? args[i + 1] : Path.Combine(Application.persistentDataPath, "smoke");
            }
            return null;
        }

        public static void Begin(GameRoot root, string folder)
        {
            root.gameObject.AddComponent<SmokeTest>().StartCoroutine(Run(root, folder));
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
    }
}
