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
    // Prefabs have no game-defined tier - "prefabs are always per-level authored data" - so the two
    // tiers here are not the Game/Level pair every other resource domain has: they are the open
    // level's own templates and this DEVICE's library, which is the only cross-level sharing
    // mechanism a prefab has. This provider's header used to state that the origin split collapsed
    // to one section; the library is the second one, and picking an entry from it IMPORTS that
    // template into the level (see SearchOrigin.Library and LevelPrefabsService.TryStageFromLibrary).
    // A caller that offers this domain without staging that import writes a dangling PrefabId.
    //
    // The library is read through EnsureFetched rather than Fetch: the index rebuilds whenever the
    // prefab domain is invalidated, and re-scanning the folder each time would put a directory walk
    // and a deserialize per file behind an ordinary edit. What keeps it fresh instead is
    // EditorSearchInvalidator, which invalidates this domain on PrefabLibraryService.EntriesUpdated.
    //
    // "None" is UNCONDITIONAL, and that is why this provider contributes it rather than the caller:
    // PrefabSelectorView built a None cell as the first item of its grid regardless of who opened it,
    // because a placement pointing at no template is ordinary authored data (OpLevelObjectPrefabId
    // handles null -> X, X -> Y and X -> null as three real cases).

    /// <summary> The level's own prefab templates, plus the device library's. </summary>
    public class PrefabSearchProvider : BaseSearchProvider
    {
        private readonly GameData _gameData;
        private readonly SearchNavigationService _navigation;
        private readonly PrefabLibraryService _library;

        public override SearchDomain Domain => SearchDomain.Prefab;
        public override string PickerTitleKey => "editor_search-title_prefab";
        public override string ActionLabelKey => "editor_search-action_open";

        // A LIST, BECAUSE THESE CELLS HAVE NO PICTURE AND CANNOT HAVE ONE. Every other grid
        // domain draws something - a shape, a theme's swatches, an image - while a template
        // is a subtree of objects over a stretch of time, which has no thumbnail short of
        // rendering the level. So the grid spent a picture-shaped cell per row on nothing
        // and fitted three rows where a list fits ten, and what an author actually reads
        // here - the name and how much is inside - is two lines of text.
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

        // A TEMPLATE THAT WOULD PLACE ITSELF IS NOT OFFERED, because the operation refuses it
        // (OpLevelObjectPrefabId) and a picker that lists a choice which then does nothing is worse
        // than one that never listed it. The host is GameData.ActivePrefabId and nothing narrower:
        // this domain is only picked for a placement in the ACTIVE scope, so outside Prefab Mode
        // there is no host and nothing is filtered - a level-hosted placement can never close a loop.
        //
        // Library entries are left alone deliberately. A template that is not in the level yet has
        // no edges the level can walk, so WouldCreateCycle cannot answer for it; the import runs in
        // the same undo step as the assignment and the operation refuses that assignment anyway.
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