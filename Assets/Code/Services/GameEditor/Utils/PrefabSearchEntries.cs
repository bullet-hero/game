using System.Collections.Generic;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.Shared.Search.Models;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Utils
{
    // The merge of the prefab domain's two tiers, out of PrefabSearchProvider so it needs no
    // FileLoaderService. ONE id yields ONE entry and the level's copy survives (it may be edited). The order
    // counter runs across both tiers (SearchEntry.Order ranks the domain).

    /// <summary> Builds the prefab picker's entries from the level's templates and the device library. </summary>
    public static class PrefabSearchEntries
    {
        /// <summary>English, and the fallback for a table with no entry - which is also what the
        /// tests pin, since they build entries with no localization at all.</summary>
        public const string Unnamed = "(unnamed)";

        private const string UnnamedKey = "editor_search_unnamed";
        private const string ObjectsKey = "editor_search_prefab-objects";

        public static void Collect(IReadOnlyDictionary<PrefabId, Prefab> levelPrefabs,
            IReadOnlyDictionary<PrefabId, Prefab> libraryPrefabs, List<SearchEntry> output,
            ILocalizedText text = null)
        {
            var order = 0;

            if (levelPrefabs != null)
            {
                foreach (var prefab in levelPrefabs.Values)
                {
                    if (prefab == null) continue;
                    output.Add(Entry(prefab, SearchOrigin.Level, order++, text));
                }
            }

            if (libraryPrefabs == null) return;

            foreach (var pair in libraryPrefabs)
            {
                if (pair.Value == null) continue;
                if (levelPrefabs != null && levelPrefabs.ContainsKey(pair.Key)) continue;
                output.Add(Entry(pair.Value, SearchOrigin.Library, order++, text));
            }
        }

        private static SearchEntry Entry(Prefab prefab, SearchOrigin origin, int order,
            ILocalizedText text)
        {
            var name = string.IsNullOrEmpty(prefab.Root.Name)
                ? text == null ? Unnamed : text.GetOr(UnnamedKey, Unnamed)
                : prefab.Root.Name;

            // Counted through Smart Format (Russian needs three forms of "object"). THE ROOT COUNTS: a
            // template owns it as a FIELD (Prefab.Root), so Objects omits it and an empty template would read
            // "0 objects".
            var count = prefab.Objects.Count + 1;
            var subtitle = text == null ? $"{count} objects" : text.Get(ObjectsKey, count);

            return SearchEntry.Of(SearchDomain.Prefab, SearchPayload.Of(prefab.PrefabId), name,
                subtitle, order: order, origin: origin);
        }
    }
}
