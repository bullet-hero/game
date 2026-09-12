using System.Collections.Generic;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Utils
{
    // The merge of the prefab domain's two tiers, kept out of PrefabSearchProvider so it can be
    // tested without a FileLoaderService and a disk behind it - the same split SearchInvalidation
    // makes for the same reason.
    //
    // ONE ID YIELDS ONE ENTRY, and the level's copy is the one that survives: importing a library
    // prefab keeps its id (LevelPrefabsService.AddFromLibrary), so after an import the same PrefabId
    // is in both dictionaries, and a second row would offer to import what is already there. The
    // level's copy is also the one that may have been edited since.
    //
    // The order counter runs across both tiers rather than restarting, because SearchEntry.Order is
    // the catalogue position the whole domain is ranked by - a per-tier counter would interleave the
    // two lists.

    /// <summary> Builds the prefab picker's entries from the level's templates and the device library. </summary>
    public static class PrefabSearchEntries
    {
        public const string Unnamed = "(unnamed)";

        public static void Collect(IReadOnlyDictionary<PrefabId, Prefab> levelPrefabs,
            IReadOnlyDictionary<PrefabId, Prefab> libraryPrefabs, List<SearchEntry> output)
        {
            var order = 0;

            if (levelPrefabs != null)
            {
                foreach (var prefab in levelPrefabs.Values)
                {
                    if (prefab == null) continue;
                    output.Add(Entry(prefab, SearchOrigin.Level, order++));
                }
            }

            if (libraryPrefabs == null) return;

            foreach (var pair in libraryPrefabs)
            {
                if (pair.Value == null) continue;
                if (levelPrefabs != null && levelPrefabs.ContainsKey(pair.Key)) continue;
                output.Add(Entry(pair.Value, SearchOrigin.Library, order++));
            }
        }

        private static SearchEntry Entry(Prefab prefab, SearchOrigin origin, int order)
            => SearchEntry.Of(SearchDomain.Prefab, SearchPayload.Of(prefab.PrefabId),
                string.IsNullOrEmpty(prefab.Root.Name) ? Unnamed : prefab.Root.Name,
                $"{prefab.Objects.Count} objects", order: order, origin: origin);
    }
}
