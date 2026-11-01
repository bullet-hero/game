using System.Collections.Generic;
using System.Threading;
using BH.Core.Models.Scriptables;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.SDK.Services.Shapes;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Root.Services;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;
using BH.Services.Shared.Search;
using BH.Services.Shared.ShapeMesh;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // The shape domain is also the collider domain (one ShapeId is what is drawn and what is hit): the CALLER
    // names which one it asks (SearchPickerRequest title).

    /// <summary> Built-in shapes and the level's own composite shapes. </summary>
    public class ShapeSearchProvider : BaseSearchProvider, ISearchScopedFilter
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Shape;
        public override string PickerTitleKey => "editor_search-title_shape";
        public override string ActionLabelKey => "editor_search-action_open";
        public override SearchOriginMask OfferedOrigins
            => SearchOriginMask.Game | SearchOriginMask.Level | SearchOriginMask.Library;

        private readonly ShapeLibraryService _library;

        public ShapeSearchProvider(GameData gameData, GameResources gameResources,
            EditorSettings editorSettings, SearchNavigationService navigation, ShapeLibraryService library)
        {
            _library = library;
            _gameData = gameData;
            _gameResources = gameResources;
            _editorSettings = editorSettings;
            _navigation = navigation;
        }

        // The catalogue's own order is the default (Order = position in the emitted preset asset); four whole
        // filled named shapes are lifted to the front. It YIELDS (497 built-in entries are worth several
        // frames, the chunk being the object domain's setting); a domain reports once, when complete.
        public override async UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            var presets = _gameResources.ShapePresets;

            // Counted rather than hard-coded to four: a fifth form earning a name of its own would
            // otherwise take a slot the catalogue is already using, and two entries sharing an Order
            // fall back to sorting by name - a silent half-broken order instead of a working one.
            var pinned = 0;
            var order = CountPinned(presets);

            var chunk = _editorSettings.Search.IndexChunkSize;
            var sinceYield = 0;

            if (presets != null)
            {
                foreach (var entry in presets.Entries)
                {
                    if (token.IsCancellationRequested) return;
                    if (entry == null) continue;

                    var slot = IsPinned(entry.ShapeId) ? pinned++ : order++;
                    output.Add(Build(entry.ShapeId, slot, SearchOrigin.Game));

                    if (++sinceYield < chunk) continue;

                    sinceYield = 0;
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }

            if (!_gameData.ValidLevel) return;

            foreach (var shape in _gameData.Level.Resources.CompositeShapes.Values)
            {
                if (token.IsCancellationRequested) return;
                output.Add(Build(shape.ShapeId, order++, SearchOrigin.Level));
            }

            // The library tier: the personal library and collections minus what the level holds under the
            // same id; picking imports it (LibraryPickStaging) in the assignment's undo step. Titled from the
            // model: the display-name lookup cannot see a shape that is not imported yet.
            await _library.EnsureFetched(token);
            foreach (var pair in _library.ById)
            {
                if (token.IsCancellationRequested) return;
                if (_gameData.Level.Resources.CompositeShapes.ContainsKey(pair.Key)) continue;

                var name = string.IsNullOrEmpty(pair.Value.ShapeName) ? pair.Key.value.ToString() : pair.Value.ShapeName;
                output.Add(SearchEntry.Of(Domain, SearchPayload.Of(pair.Key), name, order: order++,
                    origin: SearchOrigin.Library));
            }
        }

        private static int CountPinned(ShapePresetLibraryScriptable presets)
        {
            if (presets == null) return 0;

            var count = 0;
            foreach (var entry in presets.Entries)
            {
                if (entry != null && IsPinned(entry.ShapeId)) count++;
            }

            return count;
        }

        // "Named" is ShapeForm's low band (0x01..0x04, !IsLadder), not four ids written here: a fifth named
        // form joins by itself.
        private static bool IsPinned(ShapeId shapeId)
            => ShapeCatalogService.TryDecode(shapeId, out var parameters) &&
               !parameters.Form.IsLadder &&
               parameters.IsFullTurn &&
               !parameters.IsRing &&
               !parameters.Invert;

        // The TITLE carries the words because the index matches nothing else (a Subtitle is never searched):
        // the shorthand first ("T8"), then the words (ring, half, inverted). No SearchTag: the mask is 32
        // bits with eight spent.
        private SearchEntry Build(ShapeId shapeId, int order, SearchOrigin origin)
        {
            var name = ShapePreviewUtils.GetDisplayName(_gameResources, _gameData, shapeId);
            var title = ShapeCatalogService.TryDecode(shapeId, out var parameters)
                ? DescribeBuiltIn(name, parameters)
                : name;

            return SearchEntry.Of(Domain, SearchPayload.Of(shapeId), title,
                order: order, origin: origin);
        }

        private static string DescribeBuiltIn(string name, ShapeParameters parameters)
        {
            var words = ShapeCatalogService.GetDisplayName(parameters);
            var form = parameters.Form.Name;

            // GetDisplayName leads with the form, which the name already says.
            if (words.Length <= form.Length + 2) return name;
            return $"{name}  ({words.Substring(form.Length + 2)})";
        }

        // The triangles come from ShapePreviewUtils, which applies no offset of its own - see Core's
        // AGENTS.md on normalization. A VisualPivot shift here is what once put the preview somewhere
        // the renderer never drew.
        protected override void BindPreview(SearchCell cell, in SearchEntry entry)
        {
            var triangles = ShapePreviewUtils.GetTriangles(_gameResources, _gameData,
                entry.Payload.AsShapeId());

            cell.Preview.SetCanvas(() => new ShapePreviewCanvas(_editorSettings.ShapeEditor),
                canvas => canvas.SetTriangles(triangles));
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Shape);

        // A composite shape has no parameters to judge: it survives an unset filter and nothing else. The
        // decode happens HERE, uncached: TryDecode is arithmetic on the id, cheaper than a per-entry field
        // growing the index.

        /// <summary> Drops shapes whose parameters the picker's facet filter excludes. </summary>
        /// <summary> Nothing to measure: a facet filter is decided per shape and needs no scope. </summary>
        public void PrepareScopedFilter(in SearchQuery query)
        {
        }

        public bool Accepts(in SearchEntry entry, in SearchQuery query)
        {
            var facets = query.ShapeFacets;
            if (!facets.HasValue || facets.Value.IsAny) return true;

            return ShapeCatalogService.TryDecode(entry.Payload.AsShapeId(), out var parameters)
                   && facets.Value.Accepts(parameters);
        }
    }
}
