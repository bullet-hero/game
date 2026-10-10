using System.Collections.Generic;
using System.Threading;
using BH.Core.Services;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // No game-defined tier: the tiers are the level's templates and this DEVICE's library
    // (SearchOrigin.Library); picking a library entry IMPORTS it (LevelPrefabsService.TryStageFromLibrary) or
    // the PrefabId dangles. "None" is UNCONDITIONAL.

    /// <summary> The level's own prefab templates, plus the device library's. </summary>
    public class PrefabSearchProvider : BaseSearchProvider
    {
        private readonly GameData _gameData;
        private readonly SearchNavigationService _navigation;
        private readonly PrefabLibraryService _library;

        public override SearchDomain Domain => SearchDomain.Prefab;
        public override string PickerTitleKey => "editor_search-title_prefab";
        public override string ActionLabelKey => "editor_search-action_open";

        // A LIST: a template is a subtree over a stretch of time with no thumbnail short of rendering the
        // level.
        public override SearchCellLayout Layout => SearchCellLayout.List;

        public override SearchOriginMask OfferedOrigins => SearchOriginMask.Level | SearchOriginMask.Library;

        public PrefabSearchProvider(GameData gameData, SearchNavigationService navigation,
            PrefabLibraryService library)
        {
            _gameData = gameData;
            _navigation = navigation;
            _library = library;
        }

        public override async UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            if (!_gameData.ValidLevel) return;

            await _library.EnsureFetched(token);

            PrefabSearchEntries.Collect(_gameData.Level.Resources.Prefabs, _library.Prefabs, output, Text);

            RemoveCyclicTemplates(output);
        }

        // A template that would place itself is NOT offered (OpLevelObjectPrefabId refuses it): the host is
        // GameData.ActivePrefabId, so outside Prefab Mode nothing is filtered. Library entries are left
        // alone: not in the level yet, so WouldCreateCycle cannot answer.
        private void RemoveCyclicTemplates(List<SearchEntry> output)
        {
            var host = _gameData.ActivePrefabId;
            if (host == null) return;

            for (var i = output.Count - 1; i >= 0; i--)
            {
                if (output[i].Origin != SearchOrigin.Level) continue;
                var candidate = new PrefabId(output[i].Payload.Guid);
                if (!PrefabMaterializer.WouldCreateCycle(host, candidate, _gameData.Level)) continue;
                output.RemoveAt(i);
            }
        }

        public override void CollectFixedOptions(List<SearchFixedOption> output, SearchPayload current)
        {
            output.Add(new SearchFixedOption("editor_search-option_none", SearchPayload.Of(PrefabId.Null),
                current.Guid == PrefabId.NullValue, "editor_search-option_no-template"));
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Prefab);
    }
}