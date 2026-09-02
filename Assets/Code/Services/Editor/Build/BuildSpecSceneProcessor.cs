using System.Text;
using BH.Services.Shared.Build;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BH.Services.Editor.Build
{
    // The whole per-build asset exclusion, in one callback.
    //
    // Unity packs an asset into a player because something reachable from a built scene points at
    // it. `RootScope` therefore holds ONE `BuildSpec` reference, not a list, and this rewrites that
    // reference - on the temporary copy Unity processes, never on the scene in the project - to the
    // spec matching the build being made. Every other spec, and every link, icon and text only they
    // reference, is then reachable from nothing and is never packed. No stripping step, no
    // Addressables group juggling, no post-build restore that a cancelled build could skip.
    //
    // THE SCENE ON DISK IS NEVER TOUCHED, which is what makes this safe to run on a build farm and
    // what keeps the field meaningful in the Editor: whatever the author assigned is what Play mode
    // uses, and `Tools/Build/Assign Active Build Spec` is how they point it at the right one.
    //
    // It FAILS THE BUILD rather than guessing. Zero matching specs or two of them is a
    // misconfiguration whose only other outcome is a store build shipping another store's content -
    // invisible until a reviewer or a player finds it, which is far too late to be cheap.

    /// <summary> Points the built scene at this build's own <see cref="BuildSpec"/>. </summary>
    public class BuildSpecSceneProcessor : IProcessSceneWithReport, IPreprocessBuildWithReport
    {
        // ADDRESSED BY FIELD NAME, and the scope's TYPE is deliberately not referenced: naming
        // RootScope here would pull Services.Root - and with it VContainer, whose LifetimeScope it
        // derives from - into an Editor tooling assembly that otherwise needs neither. The field name
        // is the contract instead, and it is one string in one place, checked at build time with a
        // message that says the two drifted.

        /// <summary> The serialized field on <c>RootScope</c> this rewrites. </summary>
        public const string SpecFieldName = "_buildSpec";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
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
                ReportMissingSymbols(platform, channel, target, report);
                return;
            }

            var expected = BuildSpecCatalog.SpecAssetName(platform, channel);
            if (matching.Count == 0)
                throw new BuildFailedException(
                    $"No BuildSpec for {platform}/{channel}. Create '{expected}' " +
                    "(Assets/Settings/Build/) before building this pair.");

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
            Debug.Log($"[Build] {scene.name} points at '{matching[0].name}' for {platform}/{channel}.");
        }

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

        // A MISSING SYMBOL MEANS THE BUILD WAS MADE WITHOUT ITS PROFILE, and what that costs depends
        // entirely on who the binary is for. The spec asset already decided the CONTENT; the symbols
        // decide which branch the CODE compiles as, and a store build compiled as another store's
        // branch is invisible until a reviewer or a player finds it.
        //
        // So it is warned about on a development build and REFUSED on any other. Building a
        // development binary straight off a classic platform, with no profile active, is an ordinary
        // thing to do while working - it is how a quick local run is made, and failing it would make
        // the profiles mandatory for a case they were never for. Shipping one that way is not.
        //
        // Every profile the generator writes carries all three symbols, so the way out of the
        // refusal is to pick a profile, not to weaken this.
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