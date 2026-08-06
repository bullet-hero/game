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
    /// Modal collider-shape picker — mirrors TextureSelectorView's grid/game-defined+user-defined
    /// split, but each cell shows the collider's actual triangles via ColliderPreviewCanvas instead
    /// of an Image, with a resolved display name below it (ColliderId is a Guid since the int-based
    /// "colliderId == textureId by convention" shortcut no longer applies - see
    /// ColliderPreviewUtils.GetDisplayName - a raw id string wouldn't fit/read in a corner badge the
    /// way TextureSelectorView's short numeric ids do).
    /// </summary>
    public class ColliderSelectorView : View
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _gameDefinedGrid;
        private readonly VisualElement _userDefinedGrid;
        private readonly Button _none;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private Action<ColliderId> _onPicked;
        private ColliderId _currentColliderId = ColliderId.Null;

        public ColliderSelectorView(GameData gameData, GameResources gameResources,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _editorSettings = editorSettings;

            _gameDefinedGrid = Root.Q<VisualElement>("collider-selector-gamedefined-grid");
            _userDefinedGrid = Root.Q<VisualElement>("collider-selector-userdefined-grid");
            _none = Root.Q<Button>("collider-selector-none");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _none.SubscribeCallback<ClickEvent>(_ => Pick(ColliderId.Null)).AddTo(_disposables);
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
            _currentColliderId = ColliderId.Null;
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();
        }

        // allowNone is the caller's decision, not this view's: Null is a real authored state for
        // TextureObject.ColliderId (decoration - drawn, never collided with) and for a spawning
        // generator's Collider, but a caller whose field must reference a real shape would get a
        // level its own rules reject. Off by default so a new caller has to think about it.

        /// <summary> Opens the picker, highlighting currentColliderId's cell if it's in the grid (no
        /// highlight otherwise), invoking onPicked with the chosen colliderId once, or never if
        /// cancelled/closed. With allowNone the picker also offers Null ("no collider"). </summary>
        public void Open(ColliderId currentColliderId, Action<ColliderId> onPicked, bool allowNone = false)
        {
            _currentColliderId = currentColliderId;
            _onPicked = onPicked;
            _none.style.display = allowNone ? DisplayStyle.Flex : DisplayStyle.None;
            if (currentColliderId.IsEnabled())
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
                _gameDefinedGrid.Add(CreateCell(compositeShape.ColliderId));
            }

            if (_gameData.ValidLevel)
            {
                foreach (var collider in _gameData.Level.Resources.CompositeShapes.Values)
                    _userDefinedGrid.Add(CreateCell(collider.ColliderId));
            }
        }

        private VisualElement CreateCell(ColliderId colliderId)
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
            if (colliderId == _currentColliderId)
                previewContainer.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            var preview = new ColliderPreviewCanvas(_editorSettings);
            preview.style.width = Length.Percent(100);
            preview.style.height = Length.Percent(100);
            preview.SetTriangles(ColliderPreviewUtils.GetTriangles(_gameResources, _gameData, colliderId));
            previewContainer.Add(preview);
            cell.Add(previewContainer);

            var name = ColliderPreviewUtils.GetDisplayName(_gameResources, _gameData, colliderId);
            var nameLabel = new Label(name) { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("text1");
            nameLabel.style.fontSize = 12;
            nameLabel.style.marginTop = 2;
            nameLabel.style.whiteSpace = WhiteSpace.Normal;
            nameLabel.style.unityTextAlign = TextAnchor.UpperCenter;
            cell.Add(nameLabel);

            cell.RegisterCallback<ClickEvent>(_ => Pick(colliderId));
            return cell;
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(ColliderId colliderId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(colliderId);
        }
    }
}
