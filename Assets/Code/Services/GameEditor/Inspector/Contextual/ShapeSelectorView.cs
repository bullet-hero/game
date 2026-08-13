using System;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal shape picker — mirrors TextureSelectorView's grid/game-defined+user-defined
    /// split, but each cell shows the shape's actual triangles via ShapePreviewCanvas instead
    /// of an Image, with a resolved display name below it (ShapeId is a Guid since the int-based
    /// "shapeId == textureId by convention" shortcut no longer applies - see
    /// ShapePreviewUtils.GetDisplayName - a raw id string wouldn't fit/read in a corner badge the
    /// way TextureSelectorView's short numeric ids do).
    /// </summary>
    public class ShapeSelectorView : View
    {
        public const string DefaultTitle = "Select Shape";
        public const string ColliderTitle = "Select Collider";

        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _gameDefinedGrid;
        private readonly VisualElement _userDefinedGrid;
        private readonly Label _title;
        private readonly Button _none;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private Action<ShapeId> _onPicked;
        private ShapeId _currentShapeId = ShapeId.Null;

        public ShapeSelectorView(GameData gameData, GameResources gameResources,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _editorSettings = editorSettings;

            _gameDefinedGrid = Root.Q<VisualElement>("shape-selector-gamedefined-grid");
            _userDefinedGrid = Root.Q<VisualElement>("shape-selector-userdefined-grid");
            _title = Root.Q<Label>("shape-selector-title");
            _none = Root.Q<Button>("shape-selector-none");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _none.SubscribeCallback<ClickEvent>(_ => Pick(ShapeId.Null)).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _onPicked = null;
            _currentShapeId = ShapeId.Null;
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();
        }

        // allowNone is the caller's decision, not this view's: Null is a real authored state for
        // ShapeObject.ColliderId (decoration - drawn, never collided with), for ShapeObject.ShapeId
        // (an invisible hitbox) and for a spawning generator's Collider, but a caller whose field
        // must reference a real shape would get a
        // level its own rules reject. Off by default so a new caller has to think about it.

        // One picker, two questions - so the caller names the one it is asking. A collider row
        // titled "Select Shape" reads as the wrong field being edited, and the two rows sit next to
        // each other in the Inspector, which is exactly where that confusion costs something.

        /// <summary> Opens the picker, highlighting currentShapeId's cell if it's in the grid (no
        /// highlight otherwise), invoking onPicked with the chosen shapeId once, or never if
        /// cancelled/closed. With allowNone the picker also offers Null ("no shape"); title
        /// overrides the header, which otherwise keeps whatever it last said. </summary>
        public void Open(ShapeId currentShapeId, Action<ShapeId> onPicked, bool allowNone = false,
            string title = DefaultTitle)
        {
            if (_title != null && title != null) _title.text = title;
            _currentShapeId = currentShapeId;
            _onPicked = onPicked;
            _none.style.display = allowNone ? DisplayStyle.Flex : DisplayStyle.None;
            if (currentShapeId.IsEnabled())
                _none.SetBorderColor(Color.clear, 0f); // same "current" marker every cell uses
            else
                _none.SetBorderColor(_editorSettings.SelectorCurrentColor,
                    _editorSettings.SelectorCurrentBorderWidth);
            Rebuild();
            Show();
        }

        private void Rebuild()
        {
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();

            foreach (var compositeShape in _gameResources.CompositeShapes)
            {
                _gameDefinedGrid.Add(CreateCell(compositeShape.ShapeId));
            }

            if (_gameData.ValidLevel)
            {
                foreach (var shape in _gameData.Level.Resources.CompositeShapes.Values)
                    _userDefinedGrid.Add(CreateCell(shape.ShapeId));
            }
        }

        private VisualElement CreateCell(ShapeId shapeId)
        {
            var cell = new VisualElement();
            cell.style.width = 84;
            cell.style.marginTop = 2;
            cell.style.marginRight = 2;
            cell.style.marginBottom = 2;
            cell.style.marginLeft = 2;
            cell.style.alignItems = Align.Center;

            var previewContainer = new VisualElement();
            previewContainer.AddToClassList("img1");
            previewContainer.style.width = 64;
            previewContainer.style.height = 64;
            if (shapeId == _currentShapeId)
                previewContainer.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            var preview = new ShapePreviewCanvas(_editorSettings);
            preview.style.width = Length.Percent(100);
            preview.style.height = Length.Percent(100);
            preview.SetTriangles(ShapePreviewUtils.GetTriangles(_gameResources, _gameData, shapeId));
            previewContainer.Add(preview);
            cell.Add(previewContainer);

            var name = ShapePreviewUtils.GetDisplayName(_gameResources, _gameData, shapeId);
            var nameLabel = new Label(name) { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("text1");
            nameLabel.style.fontSize = 12;
            nameLabel.style.marginTop = 2;
            nameLabel.style.whiteSpace = WhiteSpace.Normal;
            nameLabel.style.unityTextAlign = TextAnchor.UpperCenter;
            cell.Add(nameLabel);

            cell.RegisterCallback<ClickEvent>(_ => Pick(shapeId));
            return cell;
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(ShapeId shapeId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(shapeId);
        }
    }
}
