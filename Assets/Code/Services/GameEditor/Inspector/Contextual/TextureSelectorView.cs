using System;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enum.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal texture picker — a grid of plain images (no search, unlike ParentSelectorView),
    /// split into Game-defined (GameResources presets, ids 0..TexturePresetsCount-1) and
    /// User-defined (the current level's custom Resources.Textures, negative ids) groups.
    ///
    /// Both a texture's cell here and the caller's own preview need to show only the texture's
    /// registered sub-rect (built-in presets are packed into one shared atlas, see
    /// RegistryManager.RegisterGameDefined/GameResources.CalculateAtlasUV) rather than the whole
    /// backing texture — done via UI Toolkit's Image.uv (normalized, bottom-left origin), which
    /// is exactly the space TextureRegistry already stores tiling/offset in (Unity Material-style:
    /// scale=(uv.x,uv.y), offset=(uv.z,uv.w)), so no space-conversion math is needed — it's a
    /// direct assignment. (Image.sourceRect is the other option UI Toolkit offers, but that one
    /// is pixel-space with a top-left origin — it would need an extra UV-to-pixel round trip for
    /// data already sitting in the exact space .uv wants.)
    /// </summary>
    public class TextureSelectorView : View
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly RegistryManager _registryManager;
        private readonly GameResourceMetaRegistry _gameResourceMeta;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _gameDefinedGrid;
        private readonly VisualElement _userDefinedGrid;
        private readonly Button _none;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private Action<TextureResourceId> _onPicked;
        private TextureResourceId _currentTextureResourceId = TextureResourceId.Null;

        public TextureSelectorView(GameData gameData, GameResources gameResources,
            RegistryManager registryManager, GameResourceMetaRegistry gameResourceMeta,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _registryManager = registryManager;
            _gameResourceMeta = gameResourceMeta;
            _editorSettings = editorSettings;

            _gameDefinedGrid = Root.Q<VisualElement>("texture-selector-gamedefined-grid");
            _userDefinedGrid = Root.Q<VisualElement>("texture-selector-userdefined-grid");
            _none = Root.Q<Button>("texture-selector-none");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _none.SubscribeCallback<ClickEvent>(_ => Pick(TextureResourceId.Null)).AddTo(_disposables);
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
            _currentTextureResourceId = TextureResourceId.Null;
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();
        }

        // allowNone follows ShapeSelectorView's shape - the caller decides, off by default - but for
        // a texture Null is the ordinary authored state rather than an exotic one: a ShapeObject
        // draws its own geometry and only optionally has an image painted onto it.

        /// <summary> Opens the picker, highlighting currentTextureResourceId's cell if it's in the
        /// grid (no highlight otherwise), invoking onPicked with the chosen textureResourceId once,
        /// or never if cancelled/closed. With allowNone the picker also offers Null ("no image"). </summary>
        public void Open(TextureResourceId currentTextureResourceId, Action<TextureResourceId> onPicked,
            bool allowNone = false)
        {
            _currentTextureResourceId = currentTextureResourceId;
            _onPicked = onPicked;
            _none.style.display = allowNone ? DisplayStyle.Flex : DisplayStyle.None;
            if (currentTextureResourceId.IsValid())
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

            for (var textureResourceIndex = 0; textureResourceIndex < _gameResources.TexturePresetsCount; textureResourceIndex++)
                _gameDefinedGrid.Add(CreateCell(GameResources.GetTextureResourceId(textureResourceIndex)));

            if (_gameData.ValidLevel)
                foreach (var resource in _gameData.Level.Resources.Textures.Values)
                    _userDefinedGrid.Add(CreateCell(resource.TextureResourceId));
        }

        private VisualElement CreateCell(TextureResourceId textureResourceId)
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

            // A cell is 64px of picture with an id in the corner - there is no room for a license
            // line, so it goes in the tooltip. The Metadata tab is where licensing is actually read;
            // this is a reminder at the moment of picking.
            if (textureResourceId.IsGameDefined()
                && _gameResourceMeta.TryGet(ResourceType.Texture, textureResourceId.value, out var metaEntry))
                cell.tooltip = LicensingDisplayUtils.GetGameResourceSummary(metaEntry);

            if (textureResourceId == _currentTextureResourceId)
                cell.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            var image = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.style.width = Length.Percent(100);
            image.style.height = Length.Percent(100);
            if (_registryManager.Textures.Indexes.TryGetValue(textureResourceId, out var entry))
            {
                image.image = entry.Texture;
                var uv = entry.UV; // (scale.x, scale.y, offset.z, offset.w) — see TextureRegistry.Register
                image.uv = new Rect(uv.z, uv.w, uv.x, uv.y);
            }
            cell.Add(image);

            // Plain id number in a corner — identifies the texture without covering it.
            var idLabel = new Label(textureResourceId.value.ToString()) { pickingMode = PickingMode.Ignore };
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

            cell.RegisterCallback<ClickEvent>(_ => Pick(textureResourceId));
            return cell;
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(TextureResourceId textureResourceId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(textureResourceId);
        }
    }
}
