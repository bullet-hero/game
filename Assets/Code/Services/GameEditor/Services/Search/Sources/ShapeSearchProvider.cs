using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Primitives;
using BH.SDK.Services.Shapes;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;
using BH.Services.Root.Services;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // The shape domain is also the collider domain: one ShapeId describes both what is drawn and what
    // is hit, so one provider answers both questions and the CALLER names which one it is asking
    // (SearchPickerRequest carries its own title). A collider row titled "Select Shape" reads as the
    // wrong field being edited, and the two sit next to each other in the Inspector.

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

        // THE CATALOGUE'S OWN ORDER IS THE DEFAULT ORDER, which is why every entry carries its
        // position in it. Sorted by name instead, the library opens on whatever happens to start with
        // an A, and the shapes an author reaches for constantly sit scattered through five hundred
        // rungs of polygons and rings. The preset asset is emitted in catalogue order
        // (ShapePresetGenerator walks EnumerateCatalog), so the running index IS that position and
        // nothing has to decode an id to find it.
        //
        // FOUR ENTRIES ARE LIFTED OUT OF IT, and that is a picker decision rather than a catalogue
        // one: the catalogue groups by FORM, so plain Circle is only reached past every square ring,
        // and plain Triangle past three forms' worth of them. The four whole filled named shapes are
        // what an author places most, so they lead - the rest of the catalogue keeps its own order
        // behind them, untouched.
        // IT YIELDS, which no other resource provider does, and the reason is the size: the built-in
        // catalogue is 497 entries, each of them decoded and given a composed display name, against
        // the tens a level's own resources amount to. That is a domain big enough to be worth spending
        // several frames on rather than one frame's worth of hitch, which is the line ISearchSource
        // draws - and the chunk is the object domain's own setting, since it answers the same
        // question. Nothing appears late because of it: a domain reports once, when it is complete.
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

        // THE LIBRARY TIER: the personal library and every collection, minus what the level already
        // holds under the same id. Picking one imports it (LibraryPickStaging) in the same undo step
        // as the assignment; a caller that cannot import opens the picker with offerLibrary: false.
            // Titled from the model itself: the display-name lookup reads the level and the game's
            // registries, neither of which holds a shape that has not been imported yet.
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

        // "Named" is ShapeForm's own low band (0x01..0x04, i.e. !IsLadder) rather than a list of four
        // ids written out here - that band exists precisely to hold the forms with names of their own,
        // so a fifth one earning a name joins these without this method changing. Whole, filled and
        // un-inverted, because a ring or a slice of a square is not the square an author asked for.
        private static bool IsPinned(ShapeId shapeId)
            => ShapeCatalogService.TryDecode(shapeId, out var parameters) &&
               !parameters.Form.IsLadder &&
               parameters.IsFullTurn &&
               !parameters.IsRing &&
               !parameters.Invert;

        // THE TITLE CARRIES THE WORDS because the index matches against nothing else - a Subtitle
        // is displayed and never searched (see SearchEntry). A built-in shape's own name decodes
        // what it is, but only in this format's shorthand: an author looking for a ring, a half or
        // an inverted shape types the word, not "T8", "S2" or "I". So both go in, the shorthand
        // first because that is what the picker is read by.
        //
        // No SearchTag is added for any of it. Tags are a 32-bit mask with eight bits already spent,
        // and what a shape IS is not a fact about its current state - which is the line SearchTag's
        // own header draws.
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
        // CLAUDE.md on normalization. A VisualPivot shift here is what once put the preview somewhere
        // the renderer never drew.
        protected override void BindPreview(SearchCell cell, in SearchEntry entry)
        {
            var triangles = ShapePreviewUtils.GetTriangles(_gameResources, _gameData,
                entry.Payload.AsShapeId());

            cell.Preview.SetCanvas(() => new ShapePreviewCanvas(_editorSettings),
                canvas => canvas.SetTriangles(triangles));
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Shape);

        // A COMPOSITE SHAPE HAS NO PARAMETERS TO JUDGE, so it survives an unset filter and nothing
        // else: the moment one axis is set, the author is asking a question about the built-in
        // catalogue, and a level-authored shape has no answer to it. Same rule as an entry with no
        // span under a frame filter - outside the question rather than the zeroth answer to it.
        //
        // The decode happens HERE rather than at collection time and is not cached: a filter narrows
        // 497 entries once per keystroke, which is 497 shifts and masks (ShapeCatalogService.TryDecode
        // is arithmetic on the id, not a lookup), against a per-entry field that would grow the index
        // for the one surface that reads it.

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