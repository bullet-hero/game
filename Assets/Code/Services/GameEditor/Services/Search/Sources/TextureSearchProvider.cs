using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Search;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // The game-defined half of this domain is empty by construction: the game ships no texture of its
    // own since the built-in shapes became geometry (see the root CLAUDE.md, "The game ships no
    // texture of its own"). The origin split is kept rather than dropped - the format still has a
    // game-defined id range, and this way the day something fills it costs no code here.
    //
    // A texture is an ATLAS ENTRY, not a whole image, so the preview carries the UV sub-rect the
    // registry recorded. Dropping it draws the whole atlas into a 64px cell, which reads as every
    // texture looking identical.

    /// <summary> The level's own textures. </summary>
    public class TextureSearchProvider : BaseSearchProvider
    {
        private readonly GameData _gameData;
        private readonly RegistryManager _registryManager;
        private readonly ResourceManager _resourceManager;
        private readonly GameResourceMetaRegistry _gameResourceMeta;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Texture;
        public override string PickerTitleKey => "editor_search-title_texture";
        public override string ActionLabelKey => "editor_search-action_open";

        // Level alone, which is what hides the origin chips and the badge here: with an empty game
        // tier a "Game" chip could only ever empty the list. Flipping this to All is the whole change
        // the day the game ships a texture of its own.
        public override SearchOriginMask OfferedOrigins => SearchOriginMask.Level;

        public TextureSearchProvider(GameData gameData, RegistryManager registryManager,
            ResourceManager resourceManager, GameResourceMetaRegistry gameResourceMeta,
            SearchNavigationService navigation)
        {
            _gameData = gameData;
            _registryManager = registryManager;
            _resourceManager = resourceManager;
            _gameResourceMeta = gameResourceMeta;
            _navigation = navigation;
        }

        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return Completed;

            // ONE tier here whatever the ids look like: the format only ever puts user-defined
            // resources in a level's own dictionaries, so there is no game-defined block to keep in
            // front, and the dictionary's order is the order the author added them in.
            var order = 0;

            foreach (var resource in _gameData.Level.Resources.Textures.Values)
            {
                var id = resource.TextureResourceId;

                output.Add(SearchEntry.Of(Domain, SearchPayload.Of(id),
                    SearchResourceTitles.ForTexture(_registryManager, _resourceManager, id),
                    id.value.ToString(), order: order++, origin: SearchOrigin.Level));
            }

            return Completed;
        }

        // Licensing has no room in a cell and goes in the tooltip, exactly as before. The Metadata tab
        // is where licensing is actually read; this is a reminder at the moment of picking.
        public override void BindCell(SearchCell cell, in SearchEntry entry, in SearchMatchRanges ranges)
        {
            base.BindCell(cell, entry, ranges);

            var id = entry.Payload.AsTextureResourceId();
            cell.tooltip = id.IsGameDefined()
                && _gameResourceMeta.TryGet(ResourceType.Texture, id.value, out var metaEntry)
                ? LicensingDisplayUtils.GetGameResourceSummary(metaEntry)
                : null;
        }

        protected override void BindPreview(SearchCell cell, in SearchEntry entry)
        {
            if (!_registryManager.Textures.Indexes.TryGetValue(entry.Payload.AsTextureResourceId(),
                    out var registryEntry))
            {
                cell.Preview.SetEmpty();
                return;
            }

            // (scale.x, scale.y, offset.z, offset.w) - see TextureRegistry.Register.
            var uv = registryEntry.UV;
            cell.Preview.SetImage(registryEntry.Texture, new Rect(uv.z, uv.w, uv.x, uv.y));
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Texture);
    }
}
