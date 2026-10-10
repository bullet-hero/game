using System.IO;
using System.Text.RegularExpressions;
using BH.SDK;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // sv has three homes and gv two, none able to see the others. On the project side because CWD is the
    // project root under the Test Runner. Docs/TESTING-LOCKS.md

    /// <summary> That the SDK's version says the same thing in all three of its homes, and the client's in both of its. </summary>
    [TestFixture]
    public class SdkVersionAgreementTests
    {
        private const string SdkRoot = "Assets/Plugins/BH.SDK";
        private const string ProjectSettingsPath = "ProjectSettings/ProjectSettings.asset";

        private static string ReadPackageVersion()
        {
            var json = File.ReadAllText(Path.Combine(SdkRoot, "package.json"));
            var match = Regex.Match(json, "\"version\"\\s*:\\s*\"(?<value>[^\"]+)\"");
            Assert.IsTrue(match.Success, "package.json declares no version at all");
            return match.Groups["value"].Value;
        }

        private static string ReadCsprojVersion()
        {
            var csproj = File.ReadAllText(Path.Combine(SdkRoot, "BH.SDK.csproj"));
            var match = Regex.Match(csproj, "<Version>(?<value>[^<]+)</Version>");
            Assert.IsTrue(match.Success, "BH.SDK.csproj declares no <Version> at all");
            return match.Groups["value"].Value;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheThreeCopiesOfTheSdkVersion_AgreeWithEachOther()
        {
            Assert.AreEqual(SdkVersion.Value, ReadPackageVersion(), "package.json disagrees with SdkVersion.cs");
            Assert.AreEqual(SdkVersion.Value, ReadCsprojVersion(), "BH.SDK.csproj disagrees with SdkVersion.cs");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheClientVersion_IsWhatProjectSettingsHolds()
        {
            var settings = File.ReadAllLines(ProjectSettingsPath);
            var bundleVersion = string.Empty;
            foreach (var line in settings)
            {
                var trimmed = line.Trim();
                if (!trimmed.StartsWith("bundleVersion:")) continue;
                bundleVersion = trimmed.Substring("bundleVersion:".Length).Trim();
                break;
            }

            Assert.IsNotEmpty(bundleVersion, "ProjectSettings.asset carries no bundleVersion");
            Assert.AreEqual(bundleVersion, Application.version,
                "Application.version is bundleVersion at runtime - a mismatch means the asset was hand-edited behind the Editor");
        }
    }
}
