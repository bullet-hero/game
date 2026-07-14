using System;
using BH.Core;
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
    /// split and cell layout exactly (same square cells, same id-corner label), but each cell shows
    /// the collider's actual triangles via ColliderPreviewCanvas instead of an Image. Necessary
    /// because base colliders implement custom collision shapes for the base textures
    /// (colliderId == textureId by convention) — a texture-based preview here would show the wrong
    /// shape for every collider whose triangles don't match its paired texture's silhouette.
    /// </summary>
    public class ColliderSelectorView : View
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _gameDefinedGrid;
        private readonly VisualElement _userDefinedGrid;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private Action<int> _onPicked;
        private int _currentColliderId = int.MinValue;

        public ColliderSelectorView(GameData gameData, GameResources gameResources,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _editorSettings = editorSettings;

            _gameDefinedGrid = Root.Q<VisualElement>("collider-selector-gamedefined-grid");
            _userDefinedGrid = Root.Q<VisualElement>("collider-selector-userdefined-grid");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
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
            _currentColliderId = int.MinValue;
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();
        }

        /// <summary> Opens the picker, highlighting currentColliderId's cell if it's in the grid (no highlight otherwise), invoking onPicked with the chosen colliderId once, or never if cancelled/closed. </summary>
        public void Open(int currentColliderId, Action<int> onPicked)
        {
            _currentColliderId = currentColliderId;
            _onPicked = onPicked;
            Rebuild();
            Show();
        }

        private void Rebuild()
        {
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();

            // Same 0..TexturePresetsCount-1 range as TextureSelectorView — game-defined colliderId
            // matches textureId 1:1 by convention.
            for (var colliderId = 0; colliderId < _gameResources.TexturePresetsCount; colliderId++)
                _gameDefinedGrid.Add(CreateCell(colliderId));

            if (_gameData.ValidLevel)
                foreach (var collider in _gameData.Level.Resources.CompositeShapes)
                    _userDefinedGrid.Add(CreateCell(collider.ColliderId));
        }

        private VisualElement CreateCell(int colliderId)
        {
            var cell = new VisualElement();
            cell.AddToClassList("img1");
            cell.style.width = 64;
            cell.style.height = 64;
            cell.style.marginTop = 2;
            cell.style.marginRight = 2;
            cell.style.marginBottom = 2;
            cell.style.marginLeft = 2;
            cell.style.position = Position.Relative;
            if (colliderId == _currentColliderId)
                cell.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            var preview = new ColliderPreviewCanvas(_editorSettings);
            preview.style.width = Length.Percent(100);
            preview.style.height = Length.Percent(100);
            preview.SetTriangles(ColliderPreviewUtils.GetTriangles(_gameResources, _gameData, colliderId));
            cell.Add(preview);

            // Plain id number in a corner — identifies the collider without covering it.
            var idLabel = new Label(colliderId.ToString()) { pickingMode = PickingMode.Ignore };
            idLabel.AddToClassList("text1");
            idLabel.style.position = Position.Absolute;
            idLabel.style.right = 2;
            idLabel.style.bottom = 2;
            idLabel.style.fontSize = 12;
            idLabel.style.color = Color.white;
            idLabel.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            idLabel.style.paddingLeft = 2;
            idLabel.style.paddingRight = 2;
            cell.Add(idLabel);

            cell.RegisterCallback<ClickEvent>(_ => Pick(colliderId));
            return cell;
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(int colliderId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(colliderId);
        }
    }
}
