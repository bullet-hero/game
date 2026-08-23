using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models.Search;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // Prefabs have no game-defined tier at all - "prefabs are always per-level authored data" - so
    // every entry here is user-defined and the origin split collapses to one section. That is a
    // property of the domain, not a gap to fill later.
    //
    // "None" is UNCONDITIONAL, and that is why this provider contributes it rather than the caller:
    // PrefabSelectorView built a None cell as the first item of its grid regardless of who opened it,
    // because a placement pointing at no template is ordinary authored data (OpLevelObjectPrefabId
    // handles null -> X, X -> Y and X -> null as three real cases).

    /// <summary> The level's own prefab templates. </summary>
    public class PrefabSearchProvider : BaseSearchProvider
    {
        private const string Unnamed = "(unnamed)";

        private readonly GameData _gameData;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Prefab;
        public override string PickerTitleKey => "editor_search-title_prefab";
        public override string ActionLabelKey => "editor_search-action_open";
        public override SearchOriginMask OfferedOrigins => SearchOriginMask.Level;

        public PrefabSearchProvider(GameData gameData, SearchNavigationService navigation)
        {
            _gameData = gameData;
            _navigation = navigation;
        }

        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return Completed;

            // One tier only - prefabs have no game-defined presets - but the counter still goes in, so
            // an unnamed template keeps its place instead of moving as its neighbours are renamed.
            var order = 0;

            foreach (var prefab in _gameData.Level.Resources.Prefabs.Values)
            {
                output.Add(SearchEntry.Of(Domain, SearchPayload.Of(prefab.PrefabId),
                    string.IsNullOrEmpty(prefab.Name) ? Unnamed : prefab.Name,
                    $"{prefab.Objects.Count} objects", order: order++, origin: SearchOrigin.Level));
            }

            return Completed;
        }

        public override void CollectFixedOptions(List<SearchFixedOption> output, SearchPayload current)
        {
            output.Add(new SearchFixedOption("editor_search-option_none", SearchPayload.Of(PrefabId.Null),
                current.Guid == PrefabId.NullValue, "the placement references no template"));
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Prefab);
    }
}
