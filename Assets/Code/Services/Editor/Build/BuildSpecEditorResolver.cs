using BH.Services.Shared.Build;
using BH.Shared.Logging;
using UnityEditor;

namespace BH.Services.Editor.Build
{
    // The Editor's answer to "which spec is this run", installed into `BuildSpecResolver` on every
    // domain load. It replaced `Tools/Build/Assign Active Build Spec`, which asked an author to
    // remember to run it and wrote the answer into the scene - so the answer outlived the question
    // and travelled to everyone else through git.
    //
    // IT RESOLVES FROM THE BUILD TARGET, not from `BuildSpecifications`. That type reports what the
    // EDITOR was compiled with, which lags a Build Profile switch by one recompile; the target and
    // the profile's own symbol list are current the moment they change. This is the same reasoning
    // `BuildSpecCatalog`'s header already gives for reading symbols rather than trusting the
    // compiled ones, and the two now share every step of it.
    //
    // THE FALLBACK IS A PAIR, NOT AN ASSET. Windows/Independent resolves through the same
    // `FindMatching` as everything else, so there is exactly one way to name a spec and a renamed or
    // moved `Spec_WIN_FREE` cannot leave a dangling reference behind. It exists because the Editor
    // always has to answer something: a platform nobody wrote a spec for is an ordinary state on a
    // machine missing a module, and the alternative to a default is the mismatch this replaced.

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