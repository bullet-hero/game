using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using BH.Services.Shared.Search.Models;
using BH.Services.Root.Services;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // A list domain with no preview: an EffectData is a parameter set, not a picture, and the old
    // picker drew exactly a name and an id for the same reason. Nothing here calls SetEmpty
    // explicitly - the base does, and a cell recycled from a domain that DOES draw pictures would
    // otherwise keep showing the last one's.

    /// <summary> Built-in effect presets and the level's own effects. </summary>
    public class EffectSearchProvider : BaseSearchProvider
    {
        private const string UnnamedKey = "editor_search_unnamed";

        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Effect;
        public override string PickerTitleKey => "editor_search-title_effect";
        public override string ActionLabelKey => "editor_search-action_open";
        public override SearchCellLayout Layout => SearchCellLayout.List;
        public override SearchOriginMask OfferedOrigins
            => SearchOriginMask.Game | SearchOriginMask.Level | SearchOriginMask.Library;

        private readonly EffectLibraryService _library;

        public EffectSearchProvider(GameData gameData, GameResources gameResources,
            SearchNavigationService navigation, EffectLibraryService library)
        {
            _library = library;
            _gameData = gameData;
            _gameResources = gameResources;
            _navigation = navigation;
        }

        public override async UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            await _library.EnsureFetched(token);

            // ONE running counter across both tiers, which is what keeps the game's own presets ahead
            // of the level's own resources now that ranking has no origin tier left to do it with.
            var order = 0;

            foreach (var preset in _gameResources.EffectDataPresets)
                output.Add(Build(preset.EffectId, preset.name, order++, SearchOrigin.Game));

            if (_gameData.ValidLevel)
            {
                foreach (var effectData in _gameData.Level.Resources.Effects.Values)
                    output.Add(Build(effectData.EffectId, effectData.Name, order++, SearchOrigin.Level));

        // THE LIBRARY TIER: the personal library and every collection, minus what the level already
        // holds under the same id. Picking one imports it (LibraryPickStaging) in the same undo step
        // as the assignment; a caller that cannot import opens the picker with offerLibrary: false.
                foreach (var pair in _library.ById)
                {
                    if (_gameData.Level.Resources.Effects.ContainsKey(pair.Key)) continue;
                    output.Add(Build(pair.Key, pair.Value.Name, order++, SearchOrigin.Library));
                }
            }
        }

        private SearchEntry Build(EffectId id, string name, int order, SearchOrigin origin)
            => SearchEntry.Of(Domain, SearchPayload.Of(id),
                string.IsNullOrEmpty(name) ? Text.Get(UnnamedKey) : name, id.value.ToString(),
                order: order, origin: origin);

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Effect);
    }
}
