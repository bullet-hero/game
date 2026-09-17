using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // Fonts are a LIST domain: a font is told apart by its name, not by a thumbnail, and a wrapping
    // grid of 64px cells showing nothing would be worse than a row that says what the font is called.
    //
    // Licensing is shown only for game-defined fonts, as before: a level's own font is described by
    // its ResourceMeta record, which the author edits on the Metadata tab.

    /// <summary> Built-in font presets and the level's own fonts. </summary>
    public class FontSearchProvider : BaseSearchProvider
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly RegistryManager _registryManager;
        private readonly ResourceManager _resourceManager;
        private readonly GameResourceMetaRegistry _gameResourceMeta;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Font;
        public override string PickerTitleKey => "editor_search-title_font";
        public override string ActionLabelKey => "editor_search-action_open";
        public override SearchCellLayout Layout => SearchCellLayout.List;
        public override SearchOriginMask OfferedOrigins => SearchOriginMask.Game | SearchOriginMask.Level;

        public FontSearchProvider(GameData gameData, GameResources gameResources,
            RegistryManager registryManager, ResourceManager resourceManager,
            GameResourceMetaRegistry gameResourceMeta, SearchNavigationService navigation)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _registryManager = registryManager;
            _resourceManager = resourceManager;
            _gameResourceMeta = gameResourceMeta;
            _navigation = navigation;
        }

        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            // ONE running counter across both tiers - see EffectSearchProvider for why.
            var order = 0;

            foreach (var preset in _gameResources.FontPresets)
                output.Add(Build(preset.FontResourceId, order++, SearchOrigin.Game));

            if (_gameData.ValidLevel)
            {
                foreach (var resource in _gameData.Level.Resources.Fonts.Values)
                    output.Add(Build(resource.FontResourceId, order++, SearchOrigin.Level));
            }

            return Completed;
        }

        private SearchEntry Build(FontResourceId id, int order, SearchOrigin origin)
            => SearchEntry.Of(Domain, SearchPayload.Of(id),
                SearchResourceTitles.ForFont(_registryManager, _resourceManager, id, Text),
                id.value.ToString(), order: order, origin: origin);

        public override void BindCell(SearchCell cell, in SearchEntry entry, in SearchMatchRanges ranges)
        {
            base.BindCell(cell, entry, ranges);

            var id = entry.Payload.AsFontResourceId();
            cell.tooltip = id.IsGameDefined()
                && _gameResourceMeta.TryGet(ResourceType.Font, id.value, out var metaEntry)
                ? LicensingDisplayUtils.GetGameResourceSummary(metaEntry)
                : null;
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Font);
    }
}
