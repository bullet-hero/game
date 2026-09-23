using System.Collections.Generic;
using System.Text;
using BH.Services.Shared.Build;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    // The producer half of the symbol system. BUILD_CLIENT.md has always said the three BH_BUILD_*
    // symbols are "set by the Unity 6 Build Profile that produces the binary", and
    // `BuildSpecCatalog.Symbols` has always read them back - but no profile existed, so every build
    // compiled with none of them and `BuildSpecSceneProcessor` could only warn about it. This is
    // what finally puts them there, and with them `BH_USE_BURST`, which had been renamed out of
    // Player Settings by hand and therefore was absent from shipped builds too.
    //
    // TWO PROFILES PER PAIR, and the variant moves exactly two things - the Burst symbol and the
    // Development Build flag. See BuildProfileVariant for why it is not a third data axis.
    //
    // THE PAIRS COME FROM THE SPEC ASSETS, not from a list of its own - see the settings asset's
    // header.
    //
    // IT REUSES A PROFILE RATHER THAN RECREATING IT, and that is the whole of "safe to run twice".
    // `CreateBuildProfile` goes through `AssetDatabase.GenerateUniqueAssetPath`, so a second run
    // would leave `WIN_STEAM_Release 1.asset` beside the first; and deleting to make room would
    // throw away every per-profile setting an author set by hand - compression, an Android
    // keystore, the output path. Only the fields this generator OWNS are ever written, and the list
    // is closed: the scripting defines and their `m_HasScriptingDefines` flag, Development Build,
    // Autoconnect Profiler, Android's Profileable Shell, Android's Debug Symbol level and format,
    // Windows' Copy PDB Files, and macOS' architecture. Everything the generator writes, `Audit`
    // reports drift on; a field in one list and not the other is a bug.

    /// <summary> Writes one Build Profile per platform-channel pair per variant. </summary>
    public static class BuildProfileGenerator
    {
        // NOT A SETTING, because it is not a choice. `BuildProfile.CreateBuildProfile` takes no path
        // and hardcodes this folder; Unity also keys a profile's remembered build output path on its
        // asset path, so moving one silently forgets where it builds to.

        /// <summary> Where Unity puts every build profile, and the only place they may live. </summary>
        public const string ProfileFolder = "Assets/Settings/Build Profiles";

        // ADDRESSED BY GUID, never by `InstalledPlatformInfo.displayName` - Android's display name is
        // "Android™", with a U+2122 in it, and a name is localized and re-spelled between versions
        // while a platform id is not. A guid that is wrong or missing is caught two ways below: the
        // module list must contain it, and the profile Unity builds from it must report the
        // BuildTarget this table expects.
        private static readonly Dictionary<GamePlatform, string> PlatformGuids = new()
        {
            { GamePlatform.Windows, "4e3c793746204150860bf175a9a41a05" },
            { GamePlatform.Linux, "cb423bfea44b4d658edb8bc5d91a3024" },
            { GamePlatform.Android, "b9b35072a6f44c2e863f17467ea3dc13" },
            { GamePlatform.IOS, "ad48d16a66894befa4d8181998c3cb09" },
            { GamePlatform.MacOS, "0d2129357eac403d8b359c2dcbf82502" },
        };

        /// <summary> The build target a profile for this platform must report, checked after Unity
        /// creates it so a wrong id in the table cannot pass silently. </summary>
        private static readonly Dictionary<GamePlatform, BuildTarget> PlatformTargets = new()
        {
            { GamePlatform.Windows, BuildTarget.StandaloneWindows64 },
            { GamePlatform.Linux, BuildTarget.StandaloneLinux64 },
            { GamePlatform.MacOS, BuildTarget.StandaloneOSX },
            { GamePlatform.Android, BuildTarget.Android },
            { GamePlatform.IOS, BuildTarget.iOS },
        };

        /// <summary> The asset name for one pair and variant - `WIN_STEAM_Release`. It is
        /// `SpecAssetName` without the `Spec_` prefix (the folder already says what these are) plus
        /// the variant, so a spec and its two profiles read as one row. </summary>
        public static string ProfileName(GamePlatform platform, GameDistributionChannel channel,
            BuildProfileVariant variant)
            => BuildSpecCatalog.PlatformSymbolName(platform) + "_" +
               BuildSpecCatalog.ChannelSymbolName(channel) + "_" + variant;

        /// <summary> True when this Editor can produce profiles for the platform at all - it has a
        /// recorded platform id and its module is installed. False is an ordinary state on a machine
        /// that does not build that platform, not a fault. </summary>
        public static bool IsPlatformAvailable(GamePlatform platform)
            => TryPlatformGuid(platform, InstalledGuids(), out _, out _);

        /// <summary> Every symbol one profile carries: the shared ones, the three BUILD_CLIENT.md
        /// requires for the pair, and - Release only - the Burst and no-checks symbols. </summary>
        public static string[] Defines(BuildProfileGeneratorScriptable settings, GamePlatform platform,
            GameDistributionChannel channel, BuildProfileVariant variant)
        {
            var defines = new List<string>();

            if (settings.SharedDefines != null)
                foreach (var define in settings.SharedDefines)
                    if (!string.IsNullOrWhiteSpace(define))
                        defines.Add(define.Trim());

            defines.AddRange(BuildSpecCatalog.ExpectedSymbols(platform, channel));

            if (variant == BuildProfileVariant.Release && !string.IsNullOrWhiteSpace(settings.BurstDefine))
                defines.Add(settings.BurstDefine.Trim());

            if (variant == BuildProfileVariant.Release && !string.IsNullOrWhiteSpace(settings.NoChecksDefine))
                defines.Add(settings.NoChecksDefine.Trim());

            // THE ONE SYMBOL THAT GOES THE OTHER WAY, and the asymmetry is the point: the two above
            // make a Release build faster, this one makes a Debug build measurable. Every profiler
            // marker in the project sits behind it, so a release binary carries no instrumentation -
            // which is what `BuildProfileAuditTests.DebugShipsProfiling_AndReleaseDoesNot` pins.
            //
            // It is deliberately NOT in Player Settings. The code asks for `UNITY_EDITOR ||
            // BH_PROFILING`, so the Editor is covered on its own, and there is no project-wide symbol
            // that could reach a release build through whatever Unity does with profile defines - see
            // the note on SharedDefines about that being unknown.
            if (variant == BuildProfileVariant.Debug && !string.IsNullOrWhiteSpace(settings.ProfilingDefine))
                defines.Add(settings.ProfilingDefine.Trim());

            return defines.ToArray();
        }

        /// <summary> Creates or updates every profile the spec assets imply, and logs what it did. </summary>
        public static void Generate(BuildProfileGeneratorScriptable settings)
        {
            if (settings == null)
            {
                Debug.LogError($"[{nameof(BuildProfileGenerator)}] No settings asset.");
                return;
            }

            var installed = InstalledGuids();
            var report = new StringBuilder();
            report.AppendLine($"[{nameof(BuildProfileGenerator)}]");

            var created = 0;
            var updated = 0;
            var skipped = 0;

            foreach (var spec in BuildSpecCatalog.FindAll())
            {
                if (spec.Platform == GamePlatform.Undefined)
                {
                    report.AppendLine($"SKIPPED '{spec.name}' - it names no platform.");
                    skipped += 2;
                    continue;
                }

                if (!TryPlatformGuid(spec.Platform, installed, out var platformGuid, out var why))
                {
                    report.AppendLine($"SKIPPED {spec.Platform}/{spec.Channel} - {why}");
                    skipped += 2;
                    continue;
                }

                foreach (BuildProfileVariant variant in System.Enum.GetValues(typeof(BuildProfileVariant)))
                {
                    var wasCreated = Write(settings, spec.Platform, spec.Channel, variant, platformGuid, report);
                    if (wasCreated == null) skipped++;
                    else if (wasCreated.Value) created++;
                    else updated++;
                }
            }

            // Deliberately NOT inside StartAssetEditing/StopAssetEditing: CreateBuildProfile calls
            // GenerateUniqueAssetPath and CreateAsset itself, and inside a batched block the
            // uniqueness check can read a stale database - which is how duplicates appear.
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            report.AppendLine($"{created} created, {updated} updated, {skipped} skipped.");
            Debug.Log(report.ToString());
        }

        // Returns true when the profile was created, false when an existing one was updated, and
        // null when nothing was written - the same three outcomes the counters report.
        private static bool? Write(BuildProfileGeneratorScriptable settings, GamePlatform platform,
            GameDistributionChannel channel, BuildProfileVariant variant, GUID platformGuid, StringBuilder report)
        {
            var name = ProfileName(platform, channel, variant);
            var path = ProfileFolder + "/" + name + ".asset";

            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
            var created = profile == null;

            if (created)
            {
                // onProfileReady is left null on purpose: it fires when a platform's REQUIRED
                // PACKAGES finish installing, not when the asset exists - CreateAsset already ran
                // by the time this returns. None of the platforms here needs a package, and a
                // closure passed there would not survive the domain reload an install causes.
                profile = BuildProfile.CreateBuildProfile(platformGuid, name);

                if (profile == null)
                {
                    report.AppendLine($"FAILED {name} - Unity created no profile for {platform}.");
                    return null;
                }
            }

            profile.scriptingDefines = Defines(settings, platform, channel, variant);

            var serialized = new SerializedObject(profile);

            // The public `scriptingDefines` setter writes the ARRAY and not this flag, and the only
            // thing that reconciles the two runs in OnEnable - which, on a profile created a line
            // ago, already ran before the array was there. Left alone it stays 0 on disk, and a
            // profile whose defines are ignored builds a store binary with no BH_BUILD_* at all.
            var hasDefines = serialized.FindProperty("m_HasScriptingDefines");
            if (hasDefines == null)
            {
                report.AppendLine($"FAILED {name} - no m_HasScriptingDefines; Unity's BuildProfile changed shape.");
                return null;
            }

            hasDefines.boolValue = true;

            // Reached THROUGH the managed reference holding this platform's settings object. A named
            // profile carries its own (WindowsPlatformSettings and friends), so this flag is its
            // own - `SharedPlatformSettings`, which fans one toggle across every classic platform,
            // is a sibling class these never use.
            var development = serialized.FindProperty("m_PlatformBuildProfile.m_Development");
            if (development == null)
            {
                report.AppendLine($"FAILED {name} - no platform settings object to set Development Build on.");
                return null;
            }

            development.boolValue = variant == BuildProfileVariant.Debug;

            if (!WriteProfiling(serialized, platform, variant, name, report))
                return null;

            if (platform == GamePlatform.Android && !WriteDebugSymbols(serialized, variant, name, report))
                return null;

            if (platform == GamePlatform.Windows && !WriteCopyPdbFiles(serialized, variant, name, report))
                return null;

            if (platform == GamePlatform.MacOS && !WriteMacArchitecture(serialized, name, report))
                return null;

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);

            if (!VerifyTarget(profile, platform, name, report)) return null;

            report.AppendLine($"  {(created ? "created" : "updated")} {name}");
            return created;
        }

        // BOTH VARIANTS SAY THE SAME THING - "this build can be profiled" - and they need two
        // different fields to say it, because a development build and a shipping build are profiled
        // by different machinery.
        //
        // Debug gets AUTOCONNECT PROFILER: it is already a development build, so the profiler can
        // attach, and having it connect on launch is the difference between catching a startup or
        // first-level frame and missing it while reaching for the Profiler window.
        //
        // Release gets PROFILEABLE SHELL, which is new in 6.6 and is the only way a NON-development
        // Android build is profilable by Android's own system tools at all. That matters here more
        // than it does in most projects: every performance figure this project has was taken in a
        // development configuration with Burst off, which is not the game - see the root CLAUDE.md
        // on BH_USE_BURST. The honest numbers can only come off a Release build, and this is what
        // lets one be measured.
        //
        // ANDROID ALONE has `m_ProfileableShell` - it is an Android build setting and no other
        // platform's settings object carries it - so it is guarded by platform and then required,
        // rather than skipped when absent: a silent skip would hide Unity renaming the field.
        // `m_ConnectProfiler` is on the shared base and must exist everywhere.
        private static bool WriteProfiling(SerializedObject serialized, GamePlatform platform,
            BuildProfileVariant variant, string name, StringBuilder report)
        {
            var connectProfiler = serialized.FindProperty("m_PlatformBuildProfile.m_ConnectProfiler");
            if (connectProfiler == null)
            {
                report.AppendLine($"FAILED {name} - no m_ConnectProfiler on the platform settings.");
                return false;
            }

            connectProfiler.boolValue = variant == BuildProfileVariant.Debug;

            if (platform != GamePlatform.Android) return true;

            var profileableShell = serialized.FindProperty("m_PlatformBuildProfile.m_ProfileableShell");
            if (profileableShell == null)
            {
                report.AppendLine($"FAILED {name} - no m_ProfileableShell on the Android platform settings.");
                return false;
            }

            profileableShell.boolValue = variant == BuildProfileVariant.Release;
            return true;
        }

        // RELEASE SHIPS THE SYMBOL TABLE, DEBUG SHIPS `Full`. Release used to ship `None`, to
        // drop the 25.7 MB `il2cpp.usym` Unity packs whenever the level is not `None` - and
        // paid with every crash report a shipped build could produce: Play Console symbolicates
        // an IL2CPP crash only from the symbols that release carried, and nothing can be
        // uploaded after the fact for a build already out there. Before 1.0.0 that trade
        // reversed: a stack from a player is worth more than those megabytes, and `SymbolTable`
        // carries the function names a stack needs without Debug's line-level `.dbg.so` info.
        //
        // DEBUG KEEPS `Full`: nobody downloads that build, it is the one being stepped
        // through, and the line-level info is what a native frame in a local session needs.
        //
        // THE FORMAT FOLLOWS THE CONTAINER, not the variant, and is read off the profile's own
        // `m_BuildAppBundle` rather than off the channel: an app bundle carries the symbols
        // INSIDE it (`IncludeInBundle`), which is what a store console reads them from, while
        // an APK has nowhere to put them and gets a zip beside it (`Zip`). `LegacyExtensions`
        // in both. Which container a channel builds is the author's own setting on the profile;
        // this only follows it.
        //
        // ANDROID ALONE, and required rather than skipped when absent - the same reasoning
        // `m_ProfileableShell` carries above.
        private static bool WriteDebugSymbols(SerializedObject serialized, BuildProfileVariant variant,
            string name, StringBuilder report)
        {
            var level = serialized.FindProperty("m_PlatformBuildProfile.m_DebugSymbolLevel");
            if (level == null)
            {
                report.AppendLine($"FAILED {name} - no m_DebugSymbolLevel on the Android platform settings.");
                return false;
            }

            var format = serialized.FindProperty("m_PlatformBuildProfile.m_DebugSymbolFormat");
            if (format == null)
            {
                report.AppendLine($"FAILED {name} - no m_DebugSymbolFormat on the Android platform settings.");
                return false;
            }

            var appBundle = serialized.FindProperty("m_PlatformBuildProfile.m_BuildAppBundle");
            if (appBundle == null)
            {
                report.AppendLine($"FAILED {name} - no m_BuildAppBundle on the Android platform settings.");
                return false;
            }

            level.intValue = WantedDebugSymbolLevel(variant);
            format.intValue = WantedDebugSymbolFormat(appBundle.boolValue);
            return true;
        }

        // `Unity.Android.Types.DebugSymbolLevel` and its sibling `DebugSymbolFormat` live in a module
        // assembly this one does not reference - every field here is reached by name through
        // SerializedObject for exactly that reason - so their members are restated as ints, and
        // `BuildProfileAuditTests` pins them.
        //
        // BOTH ARE BIT FLAGS, not ordinals, and ZERO IS A MEMBER OF NEITHER: the level is `None` 1,
        // `SymbolTable` 2, `Full` 4; the format is `Zip` 1, `IncludeInBundle` 2, `LegacyExtensions` 4.
        // Neither enum carries `[Flags]`, so the shape is read off the enum itself rather than
        // assumed - and writing 0 to mean "off" writes a value neither can name.

        /// <summary> Android's `DebugSymbolLevel` as an int: `Full` for Debug, `SymbolTable` for
        /// Release. </summary>
        public static int WantedDebugSymbolLevel(BuildProfileVariant variant)
            => variant == BuildProfileVariant.Debug ? DebugSymbolLevelFull : DebugSymbolLevelSymbolTable;

        /// <summary> Android's `DebugSymbolFormat` as an int, by container rather than by variant -
        /// `IncludeInBundle | LegacyExtensions` for an app bundle, `Zip | LegacyExtensions` for an
        /// APK. </summary>
        public static int WantedDebugSymbolFormat(bool appBundle)
            => (appBundle ? DebugSymbolFormatIncludeInBundle : DebugSymbolFormatZip)
               | DebugSymbolFormatLegacyExtensions;

        private const int DebugSymbolLevelSymbolTable = 2;
        private const int DebugSymbolLevelFull = 4;

        private const int DebugSymbolFormatZip = 1;
        private const int DebugSymbolFormatIncludeInBundle = 2;
        private const int DebugSymbolFormatLegacyExtensions = 4;

        // THE ONLY SYMBOL SWITCH A DESKTOP PROFILE HAS, so "which variants ship symbols" is
        // spelled in exactly two places: here for Windows and in `WriteDebugSymbols` for
        // Android. No other platform's settings object carries a symbol field at all - Linux'
        // and macOS' have none, and iOS leaves dSYM to Xcode - so for the rest the sentence is
        // not expressible, rather than deliberately unsaid.
        //
        // DEBUG ONLY, which is Android's decision said again rather than a second one. The
        // PDBs sit BESIDE the binary instead of inside it, so what a Release gives up is not
        // download size but readability: a crash from a player of a shipped Windows build is
        // a list of addresses, and unlike Android's there is no store-side symbolication to
        // make up for it afterwards.

        /// <summary> Whether a variant's Windows profile keeps its PDBs beside the binary:
        /// Debug does, Release does not. </summary>
        public static bool WantedCopyPdbFiles(BuildProfileVariant variant)
            => variant == BuildProfileVariant.Debug;

        private static bool WriteCopyPdbFiles(SerializedObject serialized, BuildProfileVariant variant,
            string name, StringBuilder report)
        {
            var copyPdb = serialized.FindProperty("m_PlatformBuildProfile.m_CopyPDBFiles");
            if (copyPdb == null)
            {
                report.AppendLine($"FAILED {name} - no m_CopyPDBFiles on the Windows platform settings.");
                return false;
            }

            copyPdb.boolValue = WantedCopyPdbFiles(variant);
            return true;
        }

        // APPLE SILICON ONLY. Unity creates a macOS profile as a UNIVERSAL build, and 6.6
        // deprecated Intel (x86_64) macOS for the Editor and standalone Players alike - so a profile
        // left at its default ships a doubled binary whose second half is already scheduled for
        // removal. Mac is a shipping target here, so that is a decision rather than a default, and
        // it is made once here instead of in twelve inspectors.
        //
        // MACOS ALONE, deliberately: Windows profiles carry the same `m_Architecture` property, and
        // which of x64/ARM64 a Windows build targets is the author's call, exactly like compression
        // and the Android keystore. A missing property is a hard failure rather than a skip, since
        // silently leaving a Universal build is the one outcome this exists to prevent.
        private static bool WriteMacArchitecture(SerializedObject serialized, string name, StringBuilder report)
        {
            var architecture = serialized.FindProperty("m_PlatformBuildProfile.m_Architecture");
            if (architecture == null)
            {
                report.AppendLine($"FAILED {name} - no m_Architecture on the macOS platform settings.");
                return false;
            }

            architecture.intValue = (int)OSArchitecture.ARM64;
            return true;
        }

        // The second half of "never trust the guid table": the id decides the target, so a wrong id
        // produces a profile that builds the wrong platform while looking right in every listing.
        private static bool VerifyTarget(BuildProfile profile, GamePlatform platform, string name, StringBuilder report)
        {
            if (!PlatformTargets.TryGetValue(platform, out var expected)) return true;

            var actual = (BuildTarget)new SerializedObject(profile).FindProperty("m_BuildTarget").intValue;
            if (actual == expected) return true;

            report.AppendLine($"WRONG TARGET {name} - reports {actual}, expected {expected}. " +
                              "The platform id recorded for this platform is wrong.");
            return false;
        }

        /// <summary> Reports what exists against what should, and repairs nothing - which of two
        /// profiles claiming a name should move, or whether a stray one is deliberate, is the
        /// author's call. </summary>
        public static string Audit(BuildProfileGeneratorScriptable settings)
        {
            var body = new StringBuilder();
            var installed = InstalledGuids();

            body.AppendLine("Installed platform modules:");
            foreach (var module in BuildProfile.GetInstalledPlatformModules())
                body.AppendLine($"  {module.displayName} = {module.platformGuid}");

            var expected = new HashSet<string>();
            body.AppendLine();
            body.AppendLine("Expected profiles:");

            foreach (var spec in BuildSpecCatalog.FindAll())
            {
                if (spec.Platform == GamePlatform.Undefined)
                {
                    body.AppendLine($"  '{spec.name}' names no platform - no profiles expected.");
                    continue;
                }

                if (!TryPlatformGuid(spec.Platform, installed, out _, out var why))
                {
                    body.AppendLine($"  {spec.Platform}/{spec.Channel} - SKIPPED, {why}");
                    continue;
                }

                foreach (BuildProfileVariant variant in System.Enum.GetValues(typeof(BuildProfileVariant)))
                {
                    var name = ProfileName(spec.Platform, spec.Channel, variant);
                    expected.Add(name);

                    var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfileFolder + "/" + name + ".asset");
                    if (profile == null)
                    {
                        body.AppendLine($"  {name} - MISSING");
                        continue;
                    }

                    body.AppendLine($"  {name} - {DefineDrift(settings, spec, variant, profile)}");
                }
            }

            body.AppendLine();
            body.AppendLine("Profiles claimed by no spec:");
            var strays = 0;
            foreach (var profile in BuildProfile.GetAllBuildProfiles())
            {
                if (profile == null || expected.Contains(profile.name)) continue;
                body.AppendLine($"  {profile.name} ({AssetDatabase.GetAssetPath(profile)})");
                strays++;
            }

            if (strays == 0) body.AppendLine("  none");

            return body.ToString();
        }

        private static string DefineDrift(BuildProfileGeneratorScriptable settings, BuildSpec spec,
            BuildProfileVariant variant, BuildProfile profile)
        {
            var wanted = Defines(settings, spec.Platform, spec.Channel, variant);
            var present = new HashSet<string>(profile.scriptingDefines ?? System.Array.Empty<string>());

            var missing = new StringBuilder();
            foreach (var define in wanted)
                if (!present.Contains(define))
                    missing.Append(define).Append(' ');

            var extra = new StringBuilder();
            var wantedSet = new HashSet<string>(wanted);
            foreach (var define in present)
                if (!wantedSet.Contains(define))
                    extra.Append(define).Append(' ');

            var development = new SerializedObject(profile).FindProperty("m_PlatformBuildProfile.m_Development");
            var wantsDevelopment = variant == BuildProfileVariant.Debug;
            var developmentDrift = development != null && development.boolValue != wantsDevelopment
                ? $" DEVELOPMENT is {development.boolValue}, expected {wantsDevelopment}."
                : string.Empty;

            var hasDefines = new SerializedObject(profile).FindProperty("m_HasScriptingDefines");
            var flagDrift = hasDefines != null && !hasDefines.boolValue
                ? " m_HasScriptingDefines is 0 - the defines below are ignored."
                : string.Empty;

            // Every field the generator writes is reported, or "ok" here would mean "the defines
            // match" rather than "this profile is what the generator would produce".
            var so = new SerializedObject(profile);

            var connectProfiler = so.FindProperty("m_PlatformBuildProfile.m_ConnectProfiler");
            var wantsConnect = variant == BuildProfileVariant.Debug;
            var connectDrift = connectProfiler != null && connectProfiler.boolValue != wantsConnect
                ? $" AUTOCONNECT PROFILER is {connectProfiler.boolValue}, expected {wantsConnect}."
                : string.Empty;

            var shellDrift = string.Empty;
            var symbolsDrift = string.Empty;
            if (spec.Platform == GamePlatform.Android)
            {
                var shell = so.FindProperty("m_PlatformBuildProfile.m_ProfileableShell");
                var wantsShell = variant == BuildProfileVariant.Release;
                if (shell != null && shell.boolValue != wantsShell)
                    shellDrift = $" PROFILEABLE SHELL is {shell.boolValue}, expected {wantsShell}.";

                var symbols = so.FindProperty("m_PlatformBuildProfile.m_DebugSymbolLevel");
                var wantsSymbols = WantedDebugSymbolLevel(variant);
                if (symbols != null && symbols.intValue != wantsSymbols)
                    symbolsDrift = $" DEBUG SYMBOL LEVEL is {symbols.intValue}, expected {wantsSymbols} " +
                                   "(Release ships the symbol table, Debug ships Full).";

                var format = so.FindProperty("m_PlatformBuildProfile.m_DebugSymbolFormat");
                var appBundle = so.FindProperty("m_PlatformBuildProfile.m_BuildAppBundle");
                if (format != null && appBundle != null)
                {
                    var wantsFormat = WantedDebugSymbolFormat(appBundle.boolValue);
                    if (format.intValue != wantsFormat)
                        symbolsDrift += $" DEBUG SYMBOL FORMAT is {format.intValue}, expected " +
                                        $"{wantsFormat} - an app bundle carries its symbols inside, " +
                                        "an APK gets a zip beside it.";
                }
            }

            var pdbDrift = string.Empty;
            if (spec.Platform == GamePlatform.Windows)
            {
                var copyPdb = so.FindProperty("m_PlatformBuildProfile.m_CopyPDBFiles");
                var wantsPdb = WantedCopyPdbFiles(variant);
                if (copyPdb != null && copyPdb.boolValue != wantsPdb)
                    pdbDrift = $" COPY PDB FILES is {copyPdb.boolValue}, expected {wantsPdb}.";
            }

            // Reported for macOS alone, for the same reason `WriteMacArchitecture` writes it there
            // alone. Without this an Intel or Universal macOS profile reads "ok" here, which is the
            // one drift that costs a shipped binary rather than a compile.
            var architectureDrift = string.Empty;
            if (spec.Platform == GamePlatform.MacOS)
            {
                var architecture = new SerializedObject(profile).FindProperty("m_PlatformBuildProfile.m_Architecture");
                if (architecture != null && architecture.intValue != (int)OSArchitecture.ARM64)
                    architectureDrift =
                        $" ARCHITECTURE is {(OSArchitecture)architecture.intValue}, expected {OSArchitecture.ARM64}.";
            }

            if (missing.Length == 0 && extra.Length == 0 && developmentDrift.Length == 0 &&
                flagDrift.Length == 0 && architectureDrift.Length == 0 && connectDrift.Length == 0 &&
                shellDrift.Length == 0 && symbolsDrift.Length == 0 && pdbDrift.Length == 0)
                return "ok";

            var drift = new StringBuilder("DRIFT.");
            if (missing.Length > 0) drift.Append(" missing: ").Append(missing);
            if (extra.Length > 0) drift.Append(" extra: ").Append(extra);
            drift.Append(developmentDrift).Append(flagDrift).Append(architectureDrift)
                .Append(connectDrift).Append(shellDrift).Append(symbolsDrift).Append(pdbDrift);
            return drift.ToString();
        }

        private static HashSet<GUID> InstalledGuids()
        {
            var installed = new HashSet<GUID>();
            foreach (var module in BuildProfile.GetInstalledPlatformModules())
                installed.Add(module.platformGuid);
            return installed;
        }

        // Both failures read the same from outside - no profile for this pair - so both say which
        // one it was. An uninstalled module is an ordinary state on a machine that does not build
        // that platform, not an error.
        private static bool TryPlatformGuid(GamePlatform platform, HashSet<GUID> installed,
            out GUID platformGuid, out string why)
        {
            platformGuid = default;

            if (!PlatformGuids.TryGetValue(platform, out var text))
            {
                why = $"no platform id is recorded for {platform}. Install its module and take the " +
                      "id from the module list above.";
                return false;
            }

            if (!GUID.TryParse(text, out platformGuid))
            {
                why = $"the recorded platform id '{text}' is not a GUID.";
                return false;
            }

            if (!installed.Contains(platformGuid))
            {
                why = $"the {platform} module is not installed in this Editor.";
                return false;
            }

            why = null;
            return true;
        }
    }
}