using BH.SDK;
using BH.SDK.Versions;
using UnityEngine;

namespace BH.Shared.Utils
{
    // THREE VERSIONS ON ONE LINE, and this is the only layer where all three are reachable at once:
    // Shared references BH.SDK (SdkVersion, ModelGenerations) and the engine (Application.version),
    // and nothing below it sees both. Docs/VERSIONING.md is the record of what each one means and
    // who bumps it.
    //
    // THE PREFIXES ARE THE POINT, not decoration. "0.5.5, 0.5.5, 1" is three numbers a player has
    // no way to tell apart in a bug report, and two of them being equal today makes that worse
    // rather than better - they are separate axes that happen to have started together.
    //
    // Build IS PURE and Current is the thin one, because Application.version is the only part of
    // this a test cannot supply: the value comes from Player Settings and is empty in some editor
    // contexts. So the formatting is tested and the reading is not.

    /// <summary> The <c>gv X, sv Y, mg Z</c> line the settings screen shows and a bug report quotes. </summary>
    public static class VersionText
    {
        /// <summary> The client's own version, as the player sees it labelled. </summary>
        public const string ClientPrefix = "gv";

        /// <summary> The SDK's version - semver over its public API. </summary>
        public const string SdkPrefix = "sv";

        /// <summary> The model format's generation. </summary>
        public const string ModelPrefix = "mg";

        /// <summary> The line built from three numbers already in hand. </summary>
        public static string Build(string client, string sdk, int modelGeneration) =>
            ClientPrefix + " " + client + ", " + SdkPrefix + " " + sdk + ", " + ModelPrefix + " " + modelGeneration;

        /// <summary> The line for this build. </summary>
        public static string Current() =>
            Build(Application.version, SdkVersion.Value, ModelGenerations.Current);
    }
}
