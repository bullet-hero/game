using UnityEditor;

namespace BH.Services.Editor.Build
{
    // Keeps the Steam binaries out of every non-Steam build, the half a scripting symbol cannot do. Uses
    // SetIncludeInBuildDelegate (per plugin at BUILD time, nothing written to the .meta); it must be
    // [InitializeOnLoad] because a recompile clears the registrations. BUILD_SPECIFICATIONS.md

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
