using BH.Services.Shared.Build;
using BH.Shared.Logging;
using UnityEditor;

namespace BH.Services.Editor.Build
{
    // The Editor's answer to "which spec is this run", installed into BuildSpecResolver on every domain
    // load. It resolves from the BUILD TARGET (BuildSpecifications lags a profile switch by one
    // recompile); the fallback is the Windows/Independent PAIR through FindMatching, never an asset.

    /// <summary> Picks the <see cref="BuildSpec"/> the Editor plays with. </summary>
    public static class BuildSpecEditorResolver
    {
        /// <summary> The platform a build with no spec of its own falls back to. </summary>
        public const GamePlatform DefaultPlatform = GamePlatform.Windows;

        /// <summary> The channel a build with no spec of its own falls back to. </summary>
        public const GameDistributionChannel DefaultChannel = GameDistributionChannel.Independent;

        [InitializeOnLoadMethod]
        private static void Install() => BuildSpecResolver.EditorResolver = Resolve;

        /// <summary> The spec the active build target selects, or the default pair's when it selects
        /// none. Null only when the default pair has no spec either, which leaves whatever the scene
        /// carries. </summary>
        public static BuildSpec Resolve()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            var platform = BuildSpecCatalog.ResolvePlatform(target);
            var channel = BuildSpecCatalog.ResolveChannel(target);

            var exact = FindOne(platform, channel);
            if (exact != null) return exact;

            var fallback = FindOne(DefaultPlatform, DefaultChannel);

            // Loud, because every other outcome here is silent and they look identical in Play mode.
            // The name goes through memberNameManual rather than the generic overload: this class is
            // static, and a static type cannot be a type argument.
            BHLogger.LogWarning(
                $"No single BuildSpec for {platform}/{channel} - falling back to " +
                $"{DefaultPlatform}/{DefaultChannel} ('{(fallback == null ? "none" : fallback.name)}').",
                null, nameof(BuildSpecEditorResolver));

            return fallback;
        }

        // Exactly one, never "the first of several": two specs claiming a pair is the authoring error
        // BuildSpecSceneProcessor fails the build over, and guessing here would hide it until then.
        private static BuildSpec FindOne(GamePlatform platform, GameDistributionChannel channel)
        {
            var matching = BuildSpecCatalog.FindMatching(platform, channel);
            return matching.Count == 1 ? matching[0] : null;
        }
    }
}