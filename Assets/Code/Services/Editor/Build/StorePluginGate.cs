using BH.Services.Shared.Build;
using BH.Shared.Logging;
using UnityEditor;

namespace BH.Services.Editor.Build
{
    // Keeps each store's Android library module out of every build of another channel. Same mechanism as
    // SteamPluginGate (SetIncludeInBuildDelegate, nothing written to the .meta); a recompile clears the
    // registrations, hence [InitializeOnLoad]. BUILD_SPECIFICATIONS.md

    /// <summary> Includes a store's <c>.androidlib</c> module only in builds of its own channel. </summary>
    [InitializeOnLoad]
    public static class StorePluginGate
    {
        /// <summary> Every gated module and the one channel whose builds carry it. </summary>
        public static readonly (string AndroidLibPath, GameDistributionChannel Channel)[] Modules =
        {
            ("Assets/Plugins/Android/GooglePlay.androidlib", GameDistributionChannel.GooglePlay),
            ("Assets/Plugins/Android/RuStore.androidlib", GameDistributionChannel.RuStore),
        };

        static StorePluginGate() => Apply();

        /// <summary> Registers the gate on every module in <see cref="Modules"/>. Idempotent - re-registering
        /// replaces rather than accumulates. </summary>
        public static void Apply()
        {
            foreach (var (path, channel) in Modules)
            {
                if (AssetImporter.GetAtPath(path) is not PluginImporter importer)
                {
                    BHLogger.LogWarning($"No PluginImporter at '{path}' - the {channel} module is not gated.",
                        null, nameof(StorePluginGate));
                    continue;
                }

                importer.SetIncludeInBuildDelegate(_ =>
                    BuildSpecCatalog.ResolveChannel(EditorUserBuildSettings.activeBuildTarget) == channel);
            }
        }
    }
}