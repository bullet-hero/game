using System.Collections.Generic;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.Shared.Search.Models;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Utils
{
    // The merge of the prefab domain's two tiers, kept out of PrefabSearchProvider so it can be
    // tested without a FileLoaderService and a disk behind it - the same split SearchInvalidation
    // makes for the same reason.
    //
    // ONE ID YIELDS ONE ENTRY, and the level's copy is the one that survives: importing a library
    // prefab keeps its id unless the author asked for a copy (CollectionImportService), so after an import the same PrefabId
    // is in both dictionaries, and a second row would offer to import what is already there. The
    // level's copy is also the one that may have been edited since.
    //
    // The order counter runs across both tiers rather than restarting, because SearchEntry.Order is
    // the catalogue position the whole domain is ranked by - a per-tier counter would interleave the
    // two lists.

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

            // Counted through Smart Format: Russian needs three forms of "object", which a number
            // glued to a noun cannot produce.
            //
            // THE ROOT COUNTS, and it is the one object Objects does not hold - a template owns
            // its root as a FIELD (Prefab.Root). Leaving it out made an empty template read as
            // "0 objects" while it demonstrably places something, and made every other template
            // one short of what the hierarchy lists after placing it.
            var count = prefab.Objects.Count + 1;
            var subtitle = text == null ? $"{count} objects" : text.Get(ObjectsKey, count);

            return SearchEntry.Of(SearchDomain.Prefab, SearchPayload.Of(prefab.PrefabId), name,
                subtitle, order: order, origin: origin);
        }
    }
}
