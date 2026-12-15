using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Aphae.EditorTools
{
    /// <summary>
    /// Batchmode and menu entrypoints for desktop player builds (macOS Universal and Windows x64).
    /// Version, company name, bundle ID, and icon all come from ProjectSettings.asset.
    /// </summary>
    public static class DesktopBuild
    {
        public const string ProductName = "Aphae";
        public const string CompanyName = "rsanandres";
        public const string BundleId = "com.rsanandres.aphae";
        public const string IconAssetPath = "Assets/Aphae/Icon/AphaeIcon.png";
        const string DefaultStagingDir = "Builds/staging";

        [MenuItem("Aphae/Build/macOS (Universal)")]
        public static void BuildMac()
        {
            RunTargets(BuildTarget.StandaloneOSX);
        }

        [MenuItem("Aphae/Build/Windows (x64)")]
        public static void BuildWindows()
        {
            RunTargets(BuildTarget.StandaloneWindows64);
        }

        [MenuItem("Aphae/Build/All Desktop (macOS + Windows)")]
        public static void BuildAll()
        {
            RunTargets(BuildTarget.StandaloneOSX, BuildTarget.StandaloneWindows64);
        }

        /// <summary>
        /// Writes company name, bundle ID, Mono backend, Universal macOS arch, and the placeholder icon
        /// into ProjectSettings. Reads bundleVersion from ProjectSettings.asset without modifying it.
        /// </summary>
        [MenuItem("Aphae/Build/Apply Desktop Identity")]
        public static void ApplyDesktopIdentity()
        {
            if (string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion))
                throw new InvalidOperationException("PlayerSettings.bundleVersion is empty. Set bundleVersion in ProjectSettings/ProjectSettings.asset.");

            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, BundleId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            // 2 = Universal (x86_64 + arm64) on macOS Standalone.
            PlayerSettings.SetArchitecture(NamedBuildTarget.Standalone, 2);
            EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "x64ARM64");

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath);
            if (icon == null)
                throw new InvalidOperationException($"Missing icon asset at {IconAssetPath}");

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            AssetDatabase.SaveAssets();
            Debug.Log($"[build] applied identity: company={PlayerSettings.companyName} id={BundleId} version={PlayerSettings.bundleVersion} icon={IconAssetPath}");
        }

        public static string[] EnabledScenes()
        {
            var scenes = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                    scenes.Add(scene.path);
            }
            return scenes.ToArray();
        }

        static void RunTargets(params BuildTarget[] targets)
        {
            try
            {
                string stagingDir = CommandLineArg("-outputDir") ?? Path.GetFullPath(DefaultStagingDir);
                string[] scenes = ValidateProjectBeforeBuild();

                foreach (var target in targets)
                    BuildOne(target, scenes, stagingDir);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[build] FAILED: {ex}");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        static string[] ValidateProjectBeforeBuild()
        {
            string version = PlayerSettings.bundleVersion;
            if (string.IsNullOrWhiteSpace(version))
                throw new InvalidOperationException("PlayerSettings.bundleVersion is empty.");

            string[] scenes = EnabledScenes();
            if (scenes.Length == 0)
                throw new InvalidOperationException("No enabled scenes in EditorBuildSettings.");

            foreach (string scenePath in scenes)
            {
                if (!File.Exists(scenePath))
                    throw new FileNotFoundException($"Enabled build scene does not exist: {scenePath}");
            }

            if (StyleStateGuard.Problem() is string problem)
                throw new InvalidOperationException($"Style assets are dirty before build: {problem}");

            return scenes;
        }

        static void BuildOne(BuildTarget target, string[] scenes, string stagingDir)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            {
                throw new InvalidOperationException(
                    $"Build support for {target} is not installed in Unity {Application.unityVersion}.");
            }

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            string outputPath;
            if (target == BuildTarget.StandaloneOSX)
            {
                PlayerSettings.SetArchitecture(NamedBuildTarget.Standalone, 2);
                EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "x64ARM64");
                string macDir = Path.Combine(stagingDir, "mac");
                PrepareCleanDir(macDir);
                outputPath = Path.Combine(macDir, ProductName + ".app");
            }
            else if (target == BuildTarget.StandaloneWindows64)
            {
                string winDir = Path.Combine(stagingDir, "windows", ProductName);
                PrepareCleanDir(winDir);
                outputPath = Path.Combine(winDir, ProductName + ".exe");
            }
            else
            {
                throw new NotSupportedException($"Unsupported desktop build target: {target}");
            }

            Debug.Log($"[build] starting {target} v{PlayerSettings.bundleVersion} -> {outputPath}");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded || summary.totalErrors > 0)
            {
                throw new InvalidOperationException(
                    $"Build {target} failed: result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings}");
            }

            Debug.Log(
                $"[build] succeeded {target} v{PlayerSettings.bundleVersion} -> {summary.outputPath} " +
                $"({summary.totalSize} bytes, {summary.totalTime.TotalSeconds:F1}s, warnings={summary.totalWarnings})");
        }

        static void PrepareCleanDir(string dir)
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
            Directory.CreateDirectory(dir);
        }

        static string CommandLineArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name && !string.IsNullOrEmpty(args[i + 1]))
                    return Path.GetFullPath(args[i + 1]);
            }
            return null;
        }
    }
}
