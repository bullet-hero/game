using System.Collections.Generic;
using System.Text;
using BH.Services.Shared.Build;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    // The producer of the BH_BUILD_* symbols (and BH_USE_BURST), two profiles per pair: the variant moves
    // only the Burst symbol and Development Build. Pairs come from the spec assets. Re-running reuses a
    // profile and writes only the closed list of fields it owns; Audit reports drift on the same list.

    /// <summary> Writes one Build Profile per platform-channel pair per variant. </summary>
    public static class BuildProfileGenerator
    {
        // NOT A SETTING, because it is not a choice. `BuildProfile.CreateBuildProfile` takes no path
        // and hardcodes this folder; Unity also keys a profile's remembered build output path on its
        // asset path, so moving one silently forgets where it builds to.

        /// <summary> Where Unity puts every build profile, and the only place they may live. </summary>
        public const string ProfileFolder = "Assets/Settings/Build Profiles";

        // Addressed by GUID, never by displayName ("Android" carries a U+2122, and names are re-spelled
        // between versions). A wrong guid is caught twice: the module list and the built profile's target.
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

            // The one symbol that goes the other way: it makes a Debug build measurable, and every profiler
            // marker sits behind it. Not in Player Settings (Docs/PROFILING.md, "The gate").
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
                // onProfileReady stays null: it fires when REQUIRED PACKAGES finish installing (none needed
                // here), and a closure would not survive the domain reload an install causes.
                profile = BuildProfile.CreateBuildProfile(platformGuid, name);

                if (profile == null)
                {
                    report.AppendLine($"FAILED {name} - Unity created no profile for {platform}.");
                    return null;
                }
            }

            profile.scriptingDefines = Defines(settings, platform, channel, variant);

            var serialized = new SerializedObject(profile);

            // The public `scriptingDefines` setter writes the array, not this flag, and the reconciling
            // OnEnable already ran; left at 0 the defines are ignored and the build has no BH_BUILD_*.
            var hasDefines = serialized.FindProperty("m_HasScriptingDefines");
            if (hasDefines == null)
            {
                report.AppendLine($"FAILED {name} - no m_HasScriptingDefines; Unity's BuildProfile changed shape.");
                return null;
            }

            hasDefines.boolValue = true;

            // Reached through the managed reference holding this platform's settings object; a named
            // profile has its own flag, unlike `SharedPlatformSettings`, which fans one toggle out.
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

        // Both variants say "this build can be profiled" through different fields: Debug autoconnects the
        // profiler, Release gets Android's Profileable Shell (6.6; ANDROID ALONE, so required there, not
        // skipped when absent). m_ConnectProfiler is on the shared base. BUILD_SPECIFICATIONS.md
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

        // Release ships SymbolTable, Debug ships Full; the format follows the CONTAINER (the profile's own
        // m_BuildAppBundle), not the variant. Android alone, required rather than skipped when absent.
        // Why Release stopped shipping None: Docs/Architecture/BUILD_SPECIFICATIONS.md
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

        // Unity.Android.Types lives in a module assembly this one does not reference, so the members are
        // restated as ints (BuildProfileAuditTests pins them). BIT FLAGS, and zero is a member of neither.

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

        // The only symbol switch a desktop profile has, and Debug-only: PDBs sit beside the binary, so a
        // Release gives up readability, not size. Linux, macOS and iOS have no symbol field at all.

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

        // Apple Silicon only: a macOS profile defaults to UNIVERSAL and 6.6 deprecated Intel macOS. MACOS
        // ALONE (a Windows build's x64/ARM64 is the author's call); a missing property is a hard failure.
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