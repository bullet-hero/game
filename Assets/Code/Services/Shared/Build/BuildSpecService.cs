using System;
using System.Collections.Generic;
using BH.Core.Services;
using BH.Shared.Logging;
using VContainer;

namespace BH.Services.Shared.Build
{
    // The one thing that reads the build's spec asset. Screens ask this instead of reading a symbol
    // of their own, so "what does the Google Play build show" is answered by one asset and one file
    // rather than by however many `#if`s accumulate across the UI.
    //
    // It VALIDATES rather than resolves: which spec ships is decided before the game runs (the scene
    // carries exactly one, see BuildSpec's header), so all this can do at runtime is notice that the
    // one it was handed is not the one this binary's symbols describe - a mismatch that means a
    // build was assembled wrong and would otherwise be invisible until a store rejected it.
    //
    // Everything degrades toward "nothing extra": no spec leaves an empty link list, no text
    // override and no assets, rather than throwing. The same direction as a keybinding falling back
    // to its shipped default - a misconfigured build must still boot, since that is the state in
    // which someone has to look at the logs.

    /// <summary> What this platform-channel build shows, says and carries. </summary>
    public class BuildSpecService
    {
        private static readonly IReadOnlyList<CommunityLinkAsset> NoLinks = Array.Empty<CommunityLinkAsset>();

        private readonly LocalizationService _localization;
        private readonly Dictionary<string, BuildSpecText> _texts = new();

        /// <summary> The platform this binary was compiled for. </summary>
        public GamePlatform Platform { get; }

        /// <summary> The distribution channel this binary was compiled for. </summary>
        public GameDistributionChannel Channel { get; }

        /// <summary> The spec asset the build carries, or null when none was assigned. </summary>
        public BuildSpec Spec { get; }

        // Off the SPECIFICATIONS rather than off the spec asset, which is the same distinction
        // Matches() below draws: the asset is what a build was HANDED, the two properties above are
        // what it IS, and a mismatch between them is exactly the misassembly this type reports. A
        // line quoting the asset would name the wrong build in the one case it matters.

        /// <summary> This build named the way a bug report names it - platform, channel, variant.
        /// Never translated; see BuildTypeText. </summary>
        public string BuildType => BuildTypeText.Current(Platform, Channel);

        /// <summary> The build's community links, without the null holes a deleted asset leaves in
        /// the array. Never null. </summary>
        public IReadOnlyList<CommunityLinkAsset> CommunityLinks { get; }

        // MARKED, because there are two constructors and VContainer otherwise picks the one with the
        // most parameters - which is the test-only overload, and it asks the container for a
        // GamePlatform nothing registers.
        [Inject]
        public BuildSpecService(BuildSpec spec, LocalizationService localization)
            : this(spec, localization, BuildSpecifications.GetPlatform(), BuildSpecifications.GetDistributionChannel())
        {
        }

        // The specifications are parameters and not read from BuildSpecifications here, because a
        // scripting symbol cannot be varied inside a test run: every pairing this validates would
        // otherwise be unreachable except the one the Editor itself compiles as.
        public BuildSpecService(BuildSpec spec, LocalizationService localization,
            GamePlatform platform, GameDistributionChannel channel)
        {
            _localization = localization;

            Platform = platform;
            Channel = channel;
            Spec = spec;

            if (spec == null)
                BHLogger.LogWarning<BuildSpecService>(
                    $"No BuildSpec assigned for {platform}/{channel} - this build carries no links, texts or assets of its own.");
            else if (!spec.Matches(platform, channel))
                BHLogger.LogWarning<BuildSpecService>(
                    $"This build is {platform}/{channel} but carries the {spec.Platform}/{spec.Channel} spec ('{spec.name}').");

            CommunityLinks = Compact(spec);
            IndexTexts(spec);
        }

        /// <summary> The build's own wording for <paramref name="key"/>, in the active language.
        /// False when this build says nothing about that key, which is the normal case - the string
        /// table answers everything else. </summary>
        public bool TryGetText(string key, out string text)
        {
            text = null;
            if (string.IsNullOrEmpty(key)) return false;
            if (!_texts.TryGetValue(key, out var entry)) return false;

            var language = _localization != null ? _localization.Current : null;
            return entry.TryResolve(language, out text);
        }

        /// <summary> The asset this build carries under <paramref name="id"/>, or null. </summary>
        public T GetAsset<T>(string id) where T : UnityEngine.Object
        {
            if (Spec == null || string.IsNullOrEmpty(id)) return null;

            foreach (var entry in Spec.Assets)
            {
                if (entry == null || entry.Id != id) continue;

                var asset = entry.Asset as T;
                if (asset == null)
                    BHLogger.LogWarning<BuildSpecService>(
                        $"Build asset '{id}' is a {(entry.Asset == null ? "null" : entry.Asset.GetType().Name)}, not a {typeof(T).Name}.");
                return asset;
            }

            return null;
        }

        private static IReadOnlyList<CommunityLinkAsset> Compact(BuildSpec spec)
        {
            var source = spec != null ? spec.CommunityLinks : null;
            if (source == null || source.Length == 0) return NoLinks;

            var kept = new List<CommunityLinkAsset>(source.Length);
            foreach (var link in source)
            {
                if (link == null) continue;
                kept.Add(link);
            }
            return kept;
        }

        // A duplicated key is authoring error the first entry wins, and it is reported rather than
        // repaired: which of two overrides is the right one is not something this can know.
        private void IndexTexts(BuildSpec spec)
        {
            if (spec?.Texts == null) return;

            foreach (var entry in spec.Texts)
            {
                if (entry == null || string.IsNullOrEmpty(entry.Key)) continue;
                if (_texts.ContainsKey(entry.Key))
                {
                    BHLogger.LogWarning<BuildSpecService>(
                        $"'{spec.name}' overrides '{entry.Key}' more than once - the first entry is used.");
                    continue;
                }

                _texts.Add(entry.Key, entry);
            }
        }
    }
}
