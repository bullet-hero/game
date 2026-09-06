using UnityEditor;

namespace BH.Services.Editor.Build
{
    // Keeping the Steam binaries out of every build that is not a Steam build - the half a scripting
    // symbol cannot do.
    //
    // A PLUGIN'S ONLY BUILD-TIME AXIS IS THE PLATFORM. `BH_BUILD_FREE` says nothing about which
    // files are packed, so a Windows/Independent build ships `steam_api64.dll` exactly as a
    // Windows/Steam one does. Define Constraints look like the answer and are not: Unity's own issue
    // tracker records that they are offered on native plugins while only working on managed ones,
    // and this project has no way to notice a constraint that quietly does nothing.
    //
    // SO THE MECHANISM IS `SetIncludeInBuildDelegate`, which is what the (now deprecated)
    // `BuildUtilities.RegisterShouldIncludeInBuildCallback` was folded into. Its two properties are
    // what make it the right one: it decides per plugin at BUILD time, and it writes nothing to the
    // `.meta`. Toggling `SetCompatibleWithPlatform` instead would work just as well and cost a
    // reimport in the middle of a build, a diff in git, and a project left holding a wrong importer
    // whenever a build fails before its restore - the same reasoning `BuildSpecSceneProcessor` gives
    // for rewriting the scene COPY rather than the scene.
    //
    // IT MUST RUN ON EVERY DOMAIN LOAD, and forgetting that is the whole trap. Unity keeps the
    // delegates in a static map keyed by asset path, marked `[AutoStaticsCleanupOnCodeReload]` - so
    // a recompile clears every registration and the next build silently packs everything again.
    // `[InitializeOnLoad]` is the only placement that survives that.
    //
    // THE CHANNEL IS RESOLVED INSIDE THE DELEGATE, never captured at registration: the answer is
    // read once per plugin per build, off the build target the same way `BuildSpecEditorResolver`
    // reads it, so switching Build Profile needs no recompile to take effect here.
    //
    // A plugin imported after this ran is not covered until the next reload. That gap is deliberate
    // rather than papered over with an asset postprocessor: `SteamPluginBuildVerifier` sweeps the
    // finished output regardless of what was registered, and reports what it had to remove.

    /// <summary> Excludes the Steam plugins from every build that is not a Steam build. </summary>
    [InitializeOnLoad]
    public static class SteamPluginGate
    {
        static SteamPluginGate() => Apply();

        /// <summary> Registers the gate on every plugin the catalog finds. Idempotent - the map is
        /// keyed by asset path, so re-registering replaces rather than accumulates. </summary>
        public static void Apply()
        {
            foreach (var importer in SteamPluginCatalog.FindAll())
                importer.SetIncludeInBuildDelegate(ShouldInclude);
        }

        // The path is ignored: every plugin the catalog returned is under one folder and shares one
        // answer. It stays in the signature because Unity's delegate carries it.
        private static bool ShouldInclude(string path)
        {
            var channel = BuildSpecCatalog.ResolveChannel(EditorUserBuildSettings.activeBuildTarget);
            return SteamPluginPolicy.IncludeInBuild(channel);
        }
    }
}
