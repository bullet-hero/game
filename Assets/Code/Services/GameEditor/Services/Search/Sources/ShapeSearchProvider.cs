using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.SDK.Models.Primitives;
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
            foreach (var compositeShape in _gameResources.CompositeShapes)
                output.Add(Build(compositeShape.ShapeId, SearchOrigin.Game));

            if (_gameData.ValidLevel)
            {
                foreach (var shape in _gameData.Level.Resources.CompositeShapes.Values)
                    output.Add(Build(shape.ShapeId, SearchOrigin.User));
            }

            return Completed;
        }

        private SearchEntry Build(ShapeId shapeId, SearchOrigin origin)
            => SearchEntry.Of(Domain, origin, SearchPayload.Of(shapeId),
                ShapePreviewUtils.GetDisplayName(_gameResources, _gameData, shapeId));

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
