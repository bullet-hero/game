using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.SDK.Services.Shapes;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Search;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // The shape domain is also the collider domain: one ShapeId describes both what is drawn and what
    // is hit, so one provider answers both questions and the CALLER names which one it is asking
    // (SearchPickerRequest carries its own title). A collider row titled "Select Shape" reads as the
    // wrong field being edited, and the two sit next to each other in the Inspector.

    /// <summary> Built-in shapes and the level's own composite shapes. </summary>
    public class ShapeSearchProvider : BaseSearchProvider
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Shape;
        public override string PickerTitle => "Select Shape";
        public override string ActionLabel => "Open";

        public ShapeSearchProvider(GameData gameData, GameResources gameResources,
            EditorSettings editorSettings, SearchNavigationService navigation)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _editorSettings = editorSettings;
            _navigation = navigation;
        }

        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            var presets = _gameResources.ShapePresets;
            if (presets != null)
            {
                foreach (var entry in presets.Entries)
                {
                    if (entry == null) continue;
                    output.Add(Build(entry.ShapeId, SearchOrigin.Game));
                }
            }

            if (_gameData.ValidLevel)
            {
                foreach (var shape in _gameData.Level.Resources.CompositeShapes.Values)
                    output.Add(Build(shape.ShapeId, SearchOrigin.User));
            }

            return Completed;
        }

        // THE TITLE CARRIES THE WORDS because the index matches against nothing else - a Subtitle
        // is displayed and never searched (see SearchEntry). A built-in shape's own name decodes
        // what it is, but only in this format's shorthand: an author looking for a ring, a half or
        // an inverted shape types the word, not "T8", "S2" or "I". So both go in, the shorthand
        // first because that is what the picker is read by.
        //
        // No SearchTag is added for any of it. Tags are a 32-bit mask with eight bits already spent,
        // and what a shape IS is not a fact about its current state - which is the line SearchTag's
        // own header draws.
        private SearchEntry Build(ShapeId shapeId, SearchOrigin origin)
        {
            var name = ShapePreviewUtils.GetDisplayName(_gameResources, _gameData, shapeId);
            var title = ShapeCatalogService.TryDecode(shapeId, out var parameters)
                ? DescribeBuiltIn(name, parameters)
                : name;

            return SearchEntry.Of(Domain, origin, SearchPayload.Of(shapeId), title);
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
    }
}
