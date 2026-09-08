using System.IO;
using System.Text.RegularExpressions;
using BH.SDK;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // TWO VERSIONS, FIVE COPIES BETWEEN THEM, and none of the five can see the others. sv is written
    // in SdkVersion.cs (what a consumer reads at runtime), package.json (what a package manager
    // reads) and BH.SDK.csproj (what a NuGet-style build stamps on the DLL); gv is bundleVersion in
    // ProjectSettings and Application.version at runtime. Each is read by a different tool at a
    // different time, so a copy left behind is not a compile error anywhere - it is a wrong answer
    // in a bug report months later.
    //
    // IT LIVES ON THE PROJECT SIDE RATHER THAN IN BH.SDK.Tests, and that is about the working
    // directory rather than about ownership: under the Unity Test Runner CWD is the project root, so
    // "Assets/Plugins/..." resolves (the precedent is LocalizationCoverageTests, which reads the
    // UXML tree the same way). Under `dotnet test` from Tests/BH.SDK.Tests.csproj it is
    // Tests/bin~/Debug/, where none of these paths exist.

    /// <summary> That the SDK's version says the same thing in all three of its homes, and the client's in both of its. </summary>
    [TestFixture]
    public class SdkVersionAgreementTests
    {
        private const string SdkRoot = "Assets/Plugins/BulletHeroSDK";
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
