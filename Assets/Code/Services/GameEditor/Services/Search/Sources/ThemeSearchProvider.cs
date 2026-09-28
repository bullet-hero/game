using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Search;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using UnityEngine;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;
using BH.Services.Root.Services;
using BH.Core.Models;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // Themes are collected from the RUNTIME matrices (LevelState.Themes.Matrices), not from the
    // level's resource list, because that is the set the renderer actually resolves against - a theme
    // exists as far as the game is concerned when it has a matrix. The name is a separate,
    // best-effort lookup: a theme can exist without a resolvable name, and a past bug gated existence
    // on the name lookup, which made every game-defined theme read as "not found". Don't reintroduce
    // that coupling (see ThemeDisplayUtils).
    //
    // "Null" is offered unconditionally, as it was: ThemeSelectorView built it as the first cell of
    // its game-defined section rather than behind an allowNone flag.
    //
    // A THEME CARRIES NO SUBTITLE, unlike every other resource domain, and the reason is the id's
    // TYPE: a ThemeId is a Guid, so the line would be 36 characters inside a 158px grid cell - cut to
    // "0123..." before it identifies anything, while taking the room the name and the origin badge
    // need. The other domains put an int there, which fits whole. Nothing is lost: a theme whose name
    // does not resolve falls back to that same id as its TITLE, which is the line the cell shows.

    /// <summary> Every theme the open level resolves - game-defined and level-authored alike. </summary>
    public class ThemeSearchProvider : BaseSearchProvider
    {
        private static readonly int GridSide = Mathf.RoundToInt(Mathf.Sqrt(ValueRules.ThemeCount));

        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Theme;
        public override string PickerTitleKey => "editor_search-title_theme";
        public override string ActionLabelKey => "editor_search-action_open";
        public override SearchOriginMask OfferedOrigins
            => SearchOriginMask.Game | SearchOriginMask.Level | SearchOriginMask.Library;

        private readonly ThemeLibraryService _library;

        public ThemeSearchProvider(GameData gameData, GameResources gameResources,
            SearchNavigationService navigation, ThemeLibraryService library)
        {
            _library = library;
            _gameData = gameData;
            _gameResources = gameResources;
            _navigation = navigation;
        }

        public override async UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            if (!_gameData.LevelState.Initialized) return;

            // TWO PASSES over one collection, and that is the point: Matrices is the runtime map, so
            // the game's own themes and the level's own sit mixed in it, while the picker has always
            // drawn the built-in ones first. With no origin tier left in the ranking, the only place
            // that order can live is Order - so the "not authored in this level" pass runs first and
            // numbers itself, and the level's own continue the same counter.
            var order = 0;

            CollectTier(output, levelAuthored: false, ref order);
            CollectTier(output, levelAuthored: true, ref order);

        // THE LIBRARY TIER: the personal library and every collection, minus what the level already
        // holds under the same id. Picking one imports it (LibraryPickStaging) in the same undo step
        // as the assignment; a caller that cannot import opens the picker with offerLibrary: false.
            await _library.EnsureFetched(token);
            foreach (var pair in _library.ById)
            {
                if (_gameData.LevelState.Themes.Matrices.ContainsKey(pair.Key)) continue;

                var name = string.IsNullOrEmpty(pair.Value.Name) ? pair.Key.value.ToString() : pair.Value.Name;
                output.Add(SearchEntry.Of(Domain, SearchPayload.Of(pair.Key), name, order: order++,
                    origin: SearchOrigin.Library));
            }
        }

        private void CollectTier(List<SearchEntry> output, bool levelAuthored, ref int order)
        {
            foreach (var pair in _gameData.LevelState.Themes.Matrices)
            {
                var themeId = pair.Key;

                var isLevelAuthored = _gameData.ValidLevel
                    && _gameData.Level.Resources.Themes.ContainsKey(themeId);

                if (isLevelAuthored != levelAuthored) continue;

                var name = ThemeDisplayUtils.TryGetName(_gameData, _gameResources, themeId, out var resolved)
                    ? resolved
                    : themeId.value.ToString();

                output.Add(SearchEntry.Of(Domain, SearchPayload.Of(themeId), name,
                    order: order++,
                    origin: levelAuthored ? SearchOrigin.Level : SearchOrigin.Game));
            }
        }

        protected override void BindPreview(SearchCell cell, in SearchEntry entry)
        {
            var themeId = entry.Payload.AsThemeId();

            // A library theme is in no runtime map yet, so its swatches are built from the model.
            if (_gameData.LevelState.Initialized
                && !_gameData.LevelState.Themes.Matrices.ContainsKey(themeId)
                && _library.ById.TryGetValue(themeId, out var libraryTheme))
            {
                var built = new ThemeMatrix(libraryTheme);
                cell.Preview.SetCanvas(() => new ThemeMatrixPreview(GridSide), preview => preview.SetMatrix(built));
                return;
            }

            if (!_gameData.LevelState.Initialized
                || !_gameData.LevelState.Themes.Matrices.TryGetValue(themeId, out var matrix))
            {
                cell.Preview.SetCanvas(() => new ThemeMatrixPreview(GridSide),
                    preview => preview.SetNull());
                return;
            }

            var copy = matrix;
            cell.Preview.SetCanvas(() => new ThemeMatrixPreview(GridSide),
                preview => preview.SetMatrix(copy));
        }

        public override void CollectFixedOptions(List<SearchFixedOption> output, SearchPayload current)
        {
            output.Add(new SearchFixedOption("editor_search-option_null", SearchPayload.Of(ThemeId.Null),
                current.Guid == ThemeId.NullValue, "editor_search-option_null-theme"));
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Theme);
    }
}
