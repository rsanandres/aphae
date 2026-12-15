using System.IO;
using System.Text.RegularExpressions;
using Aphae.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Aphae.Tests
{
    public class BuildSettingsTests
    {
        [Test]
        public void ProjectIdentityMatchesReleaseMetadata()
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion), "bundleVersion must be set in ProjectSettings.asset");
            Assert.AreNotEqual("1.0", PlayerSettings.bundleVersion, "bundleVersion should not stay at Unity's default 1.0");
            Assert.IsTrue(Regex.IsMatch(PlayerSettings.bundleVersion, @"^\d+\.\d+\.\d+$"),
                $"bundleVersion should be semver major.minor.patch, got '{PlayerSettings.bundleVersion}'");
            Assert.AreEqual("rsanandres", PlayerSettings.companyName);
            Assert.AreEqual("Aphae", PlayerSettings.productName);
            Assert.AreEqual("com.rsanandres.aphae", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone));
            Assert.AreEqual(ScriptingImplementation.Mono2x, PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone));
            Assert.AreEqual(2, PlayerSettings.GetArchitecture(NamedBuildTarget.Standalone), "macOS Standalone should build Universal (x86_64 + arm64)");
        }

        [Test]
        public void DefaultIconIsAssigned()
        {
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            Assert.IsNotNull(icons);
            Assert.Greater(icons.Length, 0, "default icon slot should be populated");
            Assert.IsNotNull(icons[0], "default icon texture should not be null");
            Assert.AreEqual(DesktopBuild.IconAssetPath, AssetDatabase.GetAssetPath(icons[0]));
            Assert.AreEqual(icons[0].width, icons[0].height, "icon should be square");
            Assert.GreaterOrEqual(icons[0].width, 512, "icon should be at least 512px for macOS icns and Windows exe");
        }

        [Test]
        public void BuildScenesIncludeOfficeAndExistOnDisk()
        {
            string[] scenes = DesktopBuild.EnabledScenes();
            Assert.Greater(scenes.Length, 0, "at least one scene must be enabled in Build Settings");
            CollectionAssert.Contains(scenes, "Assets/Scenes/Office.unity");
            foreach (string path in scenes)
                Assert.IsTrue(File.Exists(path), $"missing scene file: {path}");
        }
    }
}
