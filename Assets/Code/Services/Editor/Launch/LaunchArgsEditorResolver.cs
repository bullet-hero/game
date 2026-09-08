using BH.Services.Shared.Launch;
using UnityEditor;

namespace BH.Services.Editor.Launch
{
    // Installed into `LaunchArgsResolver` on every domain load, exactly as `BuildSpecEditorResolver`
    // is into its own - the one legal direction for an Editor-only assembly to answer a runtime one.
    //
    // THE ASSET IS FOUND, NOT REFERENCED. Nothing in the scene may point at it: a serialized
    // reference would travel through git and make one author's test launch everybody else's boot.
    // A project with no such asset - which is every fresh clone - answers null and Play mode behaves
    // as an ordinary launch, which is the correct default.
    //
    // RESOLVED PER CALL rather than cached, because the whole point is editing the line and pressing
    // Play. It runs once per session (`LaunchArgsService`'s constructor), so the search costs
    // nothing worth caching.

    /// <summary> The command line Play mode runs with. </summary>
    public static class LaunchArgsEditorResolver
    {
        [InitializeOnLoadMethod]
        private static void Install() => LaunchArgsResolver.EditorArgs = Resolve;

        /// <summary> The tokens the override asset asks for, or null when there is none, it is off,
        /// or it is empty. </summary>
        public static string[] Resolve()
        {
            var asset = Find();
            if (asset == null || !asset.Enabled) return null;

            var tokens = LaunchArgsParser.Split(asset.Arguments);
            return tokens.Length == 0 ? null : tokens;
        }

        // Exactly one, never "the first of several", for the reason BuildSpecEditorResolver's own
        // FindOne gives: two assets answering the same question is an authoring mistake, and picking
        // one of them hides it behind a launch that looks almost right.
        private static LaunchArgsScriptable Find()
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(LaunchArgsScriptable));
            if (guids.Length != 1) return null;

            return AssetDatabase.LoadAssetAtPath<LaunchArgsScriptable>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
        }
    }
}
