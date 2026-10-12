using System.IO;
using System.Linq;
using System.Text;
using BH.Services.Shared.Build;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BH.Services.Editor.Build
{
    // The per-build asset exclusion: RootScope holds ONE BuildSpec reference and this rewrites it on the
    // temporary scene copy (never the scene on disk). It FAILS the build on zero or two matches and on one
    // that assigned nothing, bar a scene the build cache reused. Docs/Architecture/BUILD_SPECIFICATIONS.md

    /// <summary> Points the built scene at this build's own <see cref="BuildSpec"/>. </summary>
    public class BuildSpecSceneProcessor : IProcessSceneWithReport, IPreprocessBuildWithReport,
        IPostprocessBuildWithReport
    {
        // Static because Unity constructs a fresh instance per callback, and one build is one
        // process - `OnPreprocessBuild` clears it before every build, so nothing carries over.
        private static bool _assigned;

        // Asset guid and name of the one spec this build must carry; set before the scenes are built.
        private static string _expectedSpec;
        private static string _expectedSpecName;

        /// <summary> The scenes this build was asked for, captured by <see cref="BuildSpecScenesCollector"/>;
        /// null when no collector ran. </summary>
        internal static string[] ScenesInBuild;

        /// <summary> Where the spec a target's scene was last given is recorded, beside Unity's build cache.
        /// </summary>
        public const string RecordFolder = "Library/BuildSpec";

        // Addressed by field name: naming RootScope would pull Services.Root and VContainer into this
        // tooling assembly. The name is the contract, checked at build time with a message that says so.

        /// <summary> The serialized field on <c>RootScope</c> this rewrites. </summary>
        public const string SpecFieldName = "_buildSpec";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            _assigned = false;

            var target = report.summary.platform;
            var platform = BuildSpecCatalog.ResolvePlatform(target);
            var channel = BuildSpecCatalog.ResolveChannel(target);

            if (platform == GamePlatform.Undefined)
                throw new BuildFailedException(
                    $"BUILD_CLIENT.md names no platform for build target '{target}'. Add it to GamePlatform " +
                    "and to the specification before building for it.");

            var matching = BuildSpecCatalog.FindMatching(platform, channel);
            if (matching.Count == 1)
            {
                _expectedSpec = GuidOf(matching[0]);
                _expectedSpecName = matching[0].name;
                ReportMissingSymbols(platform, channel, target, report);
                return;
            }

            var expected = BuildSpecCatalog.SpecAssetName(platform, channel);
            if (matching.Count == 0)
                throw new BuildFailedException(
                    $"No BuildSpec for {platform}/{channel}. Create '{expected}' " +
                    "(Assets/Settings/Build Specs/) before building this pair.");

            var names = new StringBuilder();
            foreach (var spec in matching) names.Append('\'').Append(spec.name).Append("' ");
            throw new BuildFailedException(
                $"{matching.Count} BuildSpecs claim {platform}/{channel}: {names}- exactly one must.");
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // No report means Play mode, where the scene is the real one and the author's own
            // assignment is what they asked to run.
            if (report == null) return;

            var scope = FindScope(scene);
            if (scope == null) return;

            var platform = BuildSpecCatalog.ResolvePlatform(report.summary.platform);
            var channel = BuildSpecCatalog.ResolveChannel(report.summary.platform);

            var matching = BuildSpecCatalog.FindMatching(platform, channel);
            if (matching.Count != 1)
                throw new BuildFailedException(
                    $"{matching.Count} BuildSpecs match {platform}/{channel} - exactly one must.");

            Assign(scope, matching[0]);
            _assigned = true;
            WriteRecord(report.summary.platform, GuidOf(matching[0]));
            Debug.Log($"[Build] {scene.name} points at '{matching[0].name}' for {platform}/{channel}.");
        }

        // The player is already written here, so this cannot prevent the binary, only refuse to call it
        // a success: a failed build is not uploaded.
        public void OnPostprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (!ShouldReportMissingAssignment(report.summary.result, _assigned)) return;
            if (CheckedTheOutput(target, report.summary.outputPath)) return;

            if (ReusedFromCache(target, out var recorded))
            {
                Debug.Log($"[Build] The root scope's scene came from the build cache unchanged; it carries " +
                          $"the spec its last build for {target} wrote ({AssetDatabase.GUIDToAssetPath(recorded)}).");
                return;
            }

            if (recorded != null && ScenesCarryTheField())
                throw new BuildFailedException(
                    $"The root scope's scene came from the build cache with the spec of an earlier build " +
                    $"({AssetDatabase.GUIDToAssetPath(recorded)}), not this one's " +
                    $"({AssetDatabase.GUIDToAssetPath(_expectedSpec)}). Build again with Clean Build.");

            throw new BuildFailedException(MissingMessage);
        }

        private const string MissingMessage =
            "No scene in this build carries a '" + SpecFieldName + "' field, so it ships with no BuildSpec: " +
            "every community link, store text and build asset is missing from it. Check that the scene " +
            "holding the root scope is in the build settings and that the field is still named that.";

        /// <summary> Whether a finished build must be refused for having assigned no spec. A build
        /// that already failed or was cancelled is left alone - its own error is the one to read. </summary>
        public static bool ShouldReportMissingAssignment(BuildResult result, bool assigned,
            bool reusedFromCache = false)
        {
            if (assigned || reusedFromCache) return false;
            return result != BuildResult.Failed && result != BuildResult.Cancelled;
        }

        // A PC player's own data says which spec it carries and is final: true when that is this build's,
        // after recording it; false only when the data cannot be read and the record is all there is.
        private static bool CheckedTheOutput(BuildTarget target, string outputPath)
        {
            var names = BuildSpecCatalog.FindAll().Select(spec => spec.name);
            var carried = BuildSpecOutputScan.Carried(BuildSpecOutputScan.DataFolder(target, outputPath), names);
            if (carried == null) return false;

            if (carried.Count == 1 && carried[0] == _expectedSpecName)
            {
                WriteRecord(target, _expectedSpec);
                Debug.Log($"[Build] The root scope's scene came from the build cache unchanged; the player's data " +
                          $"carries '{_expectedSpecName}', this build's spec.");
                return true;
            }

            if (carried.Count == 0) throw new BuildFailedException(MissingMessage);
            throw new BuildFailedException(
                $"The player's data carries {string.Join(", ", carried)}, not this build's '{_expectedSpecName}' " +
                "alone: the build cache reused a scene processed for another build. Build again with Clean Build.");
        }

        // An incremental build reuses an unchanged scene's last output without processing it again, and that
        // output already holds the spec written then: accepted only while the spec it holds is this build's.
        private static bool ReusedFromCache(BuildTarget target, out string recorded)
        {
            var path = RecordPath(target);
            recorded = File.Exists(path) ? File.ReadAllText(path).Trim() : null;
            return recorded != null && recorded == _expectedSpec && ScenesCarryTheField();
        }

        // Read as text, not opened: the same test BuildSpecAssignmentTests makes over the build settings.
        private static bool ScenesCarryTheField()
            => ScenesInBuild != null && ScenesInBuild.Any(path =>
                File.Exists(path) && File.ReadAllText(path).Contains(SpecFieldName + ":"));

        private static void WriteRecord(BuildTarget target, string specGuid)
        {
            Directory.CreateDirectory(RecordFolder);
            File.WriteAllText(RecordPath(target), specGuid);
        }

        private static string RecordPath(BuildTarget target) => Path.Combine(RecordFolder, target + ".txt");

        private static string GuidOf(Object asset)
            => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out var guid, out long _) ? guid : null;

        /// <summary> Writes <paramref name="spec"/> into the scope's spec field. </summary>
        public static void Assign(Object scope, BuildSpec spec)
        {
            var serialized = new SerializedObject(scope);
            var property = serialized.FindProperty(SpecFieldName);
            if (property == null)
                throw new BuildFailedException(
                    $"RootScope has no '{SpecFieldName}' field - BuildSpecSceneProcessor and RootScope are out of step.");

            property.objectReferenceValue = spec;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary> The component in a scene carrying the spec field, or null when it holds
        /// none - which is the ordinary answer for every scene but the one with the root scope. </summary>
        public static MonoBehaviour FindScope(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null) continue;
                if (new SerializedObject(behaviour).FindProperty(SpecFieldName) == null) continue;
                return behaviour;
            }

            return null;
        }

        // A missing symbol means the build was made without its profile: warned on a development build
        // (a quick local run), REFUSED on any other, since a store build compiled as another store's
        // branch is invisible until a player finds it. The way out is to pick a profile.
        private static void ReportMissingSymbols(GamePlatform platform, GameDistributionChannel channel,
            BuildTarget target, BuildReport report)
        {
            var present = BuildSpecCatalog.Symbols(target);
            var missing = new StringBuilder();

            foreach (var symbol in BuildSpecCatalog.ExpectedSymbols(platform, channel))
                if (!present.Contains(symbol))
                    missing.Append(symbol).Append(' ');

            if (missing.Length == 0) return;

            var message =
                $"[Build] {platform}/{channel} is missing the scripting symbols BUILD_CLIENT.md requires: " +
                $"{missing}- code gated on them compiles as the wrong branch. " +
                $"Build with the '{BuildSpecCatalog.PlatformSymbolName(platform)}_" +
                $"{BuildSpecCatalog.ChannelSymbolName(channel)}_Release' Build Profile.";

            if ((report.summary.options & BuildOptions.Development) != 0)
            {
                Debug.LogWarning(message);
                return;
            }

            throw new BuildFailedException(message);
        }
    }
}