using System.Collections.Generic;
using BH.Services.Editor.Build;
using BH.Services.Shared.Build;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;

namespace BH.Services.Shared.Tests
{
    // These CALL the generator rather than restating its rules, the same shape LocalizationTableTests
    // takes against the localization audits. A test that rebuilt the expected define list by hand
    // would pass while the generator wrote something else, which is the one failure worth catching:
    // the symbols are invisible until a store build ships with the wrong branch compiled in.
    //
    // They assert on the ASSETS ON DISK, not on what a fresh Generate would produce - the assets are
    // what a build actually uses, and the whole point is to notice when someone edits one by hand or
    // adds a spec without regenerating.
    //
    // A platform whose Editor module is not installed is skipped, because its profiles cannot exist
    // on this machine. That is a real hole in the coverage and it is the honest one: the alternative
    // is a suite that fails on every machine without every module installed.

    /// <summary> The generated Build Profiles still match the spec assets they came from. </summary>
    public class BuildProfileAuditTests
    {
        private BuildProfileGeneratorScriptable _settings;
        private List<BuildSpec> _specs;

        [SetUp]
        public void SetUp()
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(BuildProfileGeneratorScriptable));
            Assert.That(guids.Length, Is.EqualTo(1),
                "Exactly one BuildProfileGeneratorScriptable must exist - it is what every profile is generated from.");

            _settings = AssetDatabase.LoadAssetAtPath<BuildProfileGeneratorScriptable>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
            _specs = BuildSpecCatalog.FindAll();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryPair_HasBothProfiles()
        {
            foreach (var spec in _specs)
            foreach (var variant in Variants(spec))
                Assert.That(Load(spec, variant), Is.Not.Null,
                    $"'{Name(spec, variant)}' is missing - regenerate from {nameof(BuildProfileGeneratorScriptable)}.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryProfile_CarriesExactlyTheDefinesItsPairRequires()
        {
            foreach (var spec in _specs)
            foreach (var variant in Variants(spec))
            {
                var profile = Load(spec, variant);
                if (profile == null) continue; // EveryPair_HasBothProfiles reports this one.

                var expected = BuildProfileGenerator.Defines(_settings, spec.Platform, spec.Channel, variant);
                Assert.That(profile.scriptingDefines, Is.EquivalentTo(expected),
                    $"'{Name(spec, variant)}' carries the wrong scripting defines.");
            }
        }

        // Its own test, because it fails INVISIBLY: the defines are all present in the asset and the
        // Build Profiles window shows them, but Unity ignores the list, so the build compiles with
        // Player Settings' symbols alone and no BH_BUILD_* at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryProfile_HasItsScriptingDefinesFlagSet()
        {
            foreach (var spec in _specs)
            foreach (var variant in Variants(spec))
            {
                var profile = Load(spec, variant);
                if (profile == null) continue;

                var flag = new SerializedObject(profile).FindProperty("m_HasScriptingDefines");
                Assert.That(flag, Is.Not.Null, $"'{Name(spec, variant)}' has no m_HasScriptingDefines.");
                Assert.That(flag.boolValue, Is.True,
                    $"'{Name(spec, variant)}' would have its scripting defines ignored.");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ReleaseShipsBurst_AndDebugDoesNot()
        {
            foreach (var spec in _specs)
            {
                if (!BuildProfileGenerator.IsPlatformAvailable(spec.Platform)) continue;

                var release = Load(spec, BuildProfileVariant.Release);
                var debug = Load(spec, BuildProfileVariant.Debug);
                if (release == null || debug == null) continue;

                Assert.That(release.scriptingDefines, Contains.Item(_settings.BurstDefine),
                    $"'{release.name}' ships without Burst.");
                Assert.That(debug.scriptingDefines, Does.Not.Contain(_settings.BurstDefine),
                    $"'{debug.name}' has Burst on, which is what makes a job impossible to step into.");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ReleaseDropsRuntimeChecks_AndDebugKeepsThem()
        {
            foreach (var spec in _specs)
            {
                if (!BuildProfileGenerator.IsPlatformAvailable(spec.Platform)) continue;

                var release = Load(spec, BuildProfileVariant.Release);
                var debug = Load(spec, BuildProfileVariant.Debug);
                if (release == null || debug == null) continue;

                Assert.That(release.scriptingDefines, Contains.Item(_settings.NoChecksDefine),
                    $"'{release.name}' ships with il2cpp's null and array bounds checks still on.");
                Assert.That(debug.scriptingDefines, Does.Not.Contain(_settings.NoChecksDefine),
                    $"'{debug.name}' drops the checks, so a bad index there is a wild write rather "
                    + "than the exception the variant exists to produce.");
            }
        }

        // THE TEST THAT ENFORCES "PROFILING COSTS A PLAYER NOTHING". Every ProfilerMarker in this
        // project compiles behind `UNITY_EDITOR || BH_PROFILING`, so a release binary carries no
        // instrumentation at all - but only for as long as the symbol stays out of the Release
        // profiles. If it ever gets in, the failure is silent everywhere else: the build succeeds,
        // the game runs, and every player pays for markers nobody reads. It fails here instead.
        //
        // The mirror image of the two above, and the direction is the whole point: those two ask a
        // Release profile to CARRY a symbol, this one asks it not to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DebugShipsProfiling_AndReleaseDoesNot()
        {
            foreach (var spec in _specs)
            {
                if (!BuildProfileGenerator.IsPlatformAvailable(spec.Platform)) continue;

                var release = Load(spec, BuildProfileVariant.Release);
                var debug = Load(spec, BuildProfileVariant.Debug);
                if (release == null || debug == null) continue;

                Assert.That(debug.scriptingDefines, Contains.Item(_settings.ProfilingDefine),
                    $"'{debug.name}' carries no profiler markers, which is the one thing a "
                    + "development build exists to provide.");
                Assert.That(release.scriptingDefines, Does.Not.Contain(_settings.ProfilingDefine),
                    $"'{release.name}' ships this project's profiler markers to players. Nothing "
                    + "reads them there and everyone pays for them.");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void OnlyDebugProfiles_AreDevelopmentBuilds()
        {
            foreach (var spec in _specs)
            foreach (var variant in Variants(spec))
            {
                var profile = Load(spec, variant);
                if (profile == null) continue;

                var development = new SerializedObject(profile)
                    .FindProperty("m_PlatformBuildProfile.m_Development");
                Assert.That(development, Is.Not.Null,
                    $"'{Name(spec, variant)}' has no platform settings object.");
                Assert.That(development.boolValue, Is.EqualTo(variant == BuildProfileVariant.Debug),
                    $"'{Name(spec, variant)}' has the wrong Development Build flag.");
            }
        }

        // Both fail the same silent way the Development Build flag does: the profile builds, runs,
        // and simply cannot be measured - which is only noticed on the day somebody needs a number.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void OnlyDebugProfiles_AutoconnectTheProfiler()
        {
            foreach (var spec in _specs)
            foreach (var variant in Variants(spec))
            {
                var profile = Load(spec, variant);
                if (profile == null) continue;

                var connect = new SerializedObject(profile)
                    .FindProperty("m_PlatformBuildProfile.m_ConnectProfiler");
                Assert.That(connect, Is.Not.Null, $"'{Name(spec, variant)}' has no m_ConnectProfiler.");
                Assert.That(connect.boolValue, Is.EqualTo(variant == BuildProfileVariant.Debug),
                    $"'{Name(spec, variant)}' has the wrong Autoconnect Profiler flag.");
            }
        }

        // Android only, because no other platform's settings object carries the field - a Release
        // build is the only place Burst is on, so it is the only place an honest number lives.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void OnlyAndroidReleaseProfiles_AreProfileableShells()
        {
            foreach (var spec in _specs)
            {
                if (spec.Platform != GamePlatform.Android) continue;

                foreach (var variant in Variants(spec))
                {
                    var profile = Load(spec, variant);
                    if (profile == null) continue;

                    var shell = new SerializedObject(profile)
                        .FindProperty("m_PlatformBuildProfile.m_ProfileableShell");
                    Assert.That(shell, Is.Not.Null, $"'{Name(spec, variant)}' has no m_ProfileableShell.");
                    Assert.That(shell.boolValue, Is.EqualTo(variant == BuildProfileVariant.Release),
                        $"'{Name(spec, variant)}' has the wrong Profileable Shell flag.");
                }
            }
        }

        // BOTH HALVES OR NEITHER, which is why the level and the format are one test. The
        // level follows the variant - `SymbolTable` for Release, `Full` for Debug - and the
        // format follows the container the profile builds: `IncludeInBundle` for an app bundle,
        // `Zip` for an APK, `LegacyExtensions` in both. Either one wrong builds, installs and
        // runs exactly like a correct one: a Release with no symbols gives the store console
        // nothing to symbolicate a player's crash with, and a bundle whose symbols went to a
        // zip beside it gives the console nothing either. Android only, since no other
        // platform's settings object carries the fields.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryAndroidProfile_CarriesItsVariantsSymbolLevel()
        {
            foreach (var spec in _specs)
            {
                if (spec.Platform != GamePlatform.Android) continue;

                foreach (var variant in Variants(spec))
                {
                    var profile = Load(spec, variant);
                    if (profile == null) continue;

                    var serialized = new SerializedObject(profile);

                    var level = serialized.FindProperty("m_PlatformBuildProfile.m_DebugSymbolLevel");
                    Assert.That(level, Is.Not.Null, $"'{Name(spec, variant)}' has no m_DebugSymbolLevel.");
                    Assert.That(level.intValue,
                        Is.EqualTo(BuildProfileGenerator.WantedDebugSymbolLevel(variant)),
                        $"'{Name(spec, variant)}' has the wrong Debug Symbol level - Release ships " +
                        "the symbol table, Debug ships Full.");

                    var appBundle = serialized.FindProperty("m_PlatformBuildProfile.m_BuildAppBundle");
                    Assert.That(appBundle, Is.Not.Null, $"'{Name(spec, variant)}' has no m_BuildAppBundle.");

                    var format = serialized.FindProperty("m_PlatformBuildProfile.m_DebugSymbolFormat");
                    Assert.That(format, Is.Not.Null, $"'{Name(spec, variant)}' has no m_DebugSymbolFormat.");
                    Assert.That(format.intValue,
                        Is.EqualTo(BuildProfileGenerator.WantedDebugSymbolFormat(appBundle.boolValue)),
                        $"'{Name(spec, variant)}' has the wrong Debug Symbol format - an app bundle " +
                        "carries its symbols inside, an APK gets a zip beside it.");
                }
            }
        }

        // The desktop half of the same decision, and the only one a classic platform can
        // state: Windows' settings object is the one that carries a symbol field
        // (`m_CopyPDBFiles`), Linux' and macOS' carry none, and iOS leaves dSYM to Xcode. Debug
        // keeps its PDBs beside the binary; Release ships none, so a crash report from a player
        // of a shipped Windows build is a list of addresses.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryWindowsProfile_CopiesPdbFilesInDebugOnly()
        {
            foreach (var spec in _specs)
            {
                if (spec.Platform != GamePlatform.Windows) continue;

                foreach (var variant in Variants(spec))
                {
                    var profile = Load(spec, variant);
                    if (profile == null) continue;

                    var copyPdb = new SerializedObject(profile)
                        .FindProperty("m_PlatformBuildProfile.m_CopyPDBFiles");
                    Assert.That(copyPdb, Is.Not.Null, $"'{Name(spec, variant)}' has no m_CopyPDBFiles.");
                    Assert.That(copyPdb.boolValue,
                        Is.EqualTo(BuildProfileGenerator.WantedCopyPdbFiles(variant)),
                        $"'{Name(spec, variant)}' has the wrong Copy PDB Files flag - Debug keeps " +
                        "its PDBs beside the binary, Release ships none.");
                }
            }
        }

        // Mac is a shipping target and 6.6 deprecated Intel macOS, so a Universal profile is a
        // binary half of which is already scheduled for removal. It fails invisibly: the profile
        // builds, runs and reports nothing - the only symptom is a doubled download.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MacProfiles_AreAppleSiliconOnly()
        {
            foreach (var spec in _specs)
            {
                if (spec.Platform != GamePlatform.MacOS) continue;

                foreach (var variant in Variants(spec))
                {
                    var profile = Load(spec, variant);
                    if (profile == null) continue;

                    var architecture = new SerializedObject(profile)
                        .FindProperty("m_PlatformBuildProfile.m_Architecture");
                    Assert.That(architecture, Is.Not.Null,
                        $"'{Name(spec, variant)}' has no m_Architecture.");
                    Assert.That((OSArchitecture)architecture.intValue, Is.EqualTo(OSArchitecture.ARM64),
                        $"'{Name(spec, variant)}' would ship a deprecated Intel slice.");
                }
            }
        }

        // A stray is a profile nothing generates and nothing maintains, so its symbols drift out of
        // date silently and it is exactly as buildable as the real ones.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void NoProfileIsClaimedByNoSpec()
        {
            var expected = new HashSet<string>();
            foreach (var spec in _specs)
            foreach (var variant in Variants(spec))
                expected.Add(Name(spec, variant));

            foreach (var profile in BuildProfile.GetAllBuildProfiles())
            {
                if (profile == null) continue;
                Assert.That(expected, Contains.Item(profile.name),
                    $"'{profile.name}' ({AssetDatabase.GetAssetPath(profile)}) belongs to no BuildSpec.");
            }
        }

        private static IEnumerable<BuildProfileVariant> Variants(BuildSpec spec)
        {
            if (spec.Platform == GamePlatform.Undefined) yield break;
            if (!BuildProfileGenerator.IsPlatformAvailable(spec.Platform)) yield break;

            yield return BuildProfileVariant.Release;
            yield return BuildProfileVariant.Debug;
        }

        private static string Name(BuildSpec spec, BuildProfileVariant variant)
            => BuildProfileGenerator.ProfileName(spec.Platform, spec.Channel, variant);

        private static BuildProfile Load(BuildSpec spec, BuildProfileVariant variant)
            => AssetDatabase.LoadAssetAtPath<BuildProfile>(
                BuildProfileGenerator.ProfileFolder + "/" + Name(spec, variant) + ".asset");
    }
}