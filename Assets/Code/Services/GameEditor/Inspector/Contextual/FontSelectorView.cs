using System;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal font picker - a vertical list of (name, id) rows, split into Game-defined
    /// (GameResources.FontPresets) and User-defined (the current level's Resources.Fonts) groups,
    /// same Game-defined-then-User-defined split as TextureSelectorView/ShapeSelectorView.
    /// Game-defined rows show RegistryManager.Fonts' registered UniTextFont asset name; user-defined
    /// rows show ResourceManager.GetUri instead, since that's the identifier the level author
    /// actually recognizes (the asset name is just whatever the imported file happened to be called).
    /// </summary>
    public class FontSelectorView : View
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly RegistryManager _registryManager;
        private readonly ResourceManager _resourceManager;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _gameDefinedList;
        private readonly VisualElement _userDefinedList;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private readonly GameResourceMetaRegistry _gameResourceMeta;

        private Action<FontResourceId> _onPicked;
        private FontResourceId _currentFontResourceId = FontResourceId.Null;

        public FontSelectorView(GameData gameData, GameResources gameResources,
            RegistryManager registryManager, ResourceManager resourceManager,
            GameResourceMetaRegistry gameResourceMeta, EditorSettings editorSettings,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _registryManager = registryManager;
            _resourceManager = resourceManager;
            _gameResourceMeta = gameResourceMeta;
            _editorSettings = editorSettings;

            _gameDefinedList = Root.Q<VisualElement>("font-selector-gamedefined-list");
            _userDefinedList = Root.Q<VisualElement>("font-selector-userdefined-list");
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
            _currentFontResourceId = FontResourceId.Null;
            _gameDefinedList.Clear();
            _userDefinedList.Clear();
        }

        /// <summary> Opens the picker, highlighting currentFontResourceId's row if it's in the list (no highlight otherwise), invoking onPicked with the chosen fontResourceId once, or never if cancelled/closed. </summary>
        public void Open(FontResourceId currentFontResourceId, Action<FontResourceId> onPicked)
        {
            _currentFontResourceId = currentFontResourceId;
            _onPicked = onPicked;
            Rebuild();
            Show();
        }

        private void Rebuild()
        {
            _gameDefinedList.Clear();
            _userDefinedList.Clear();

            foreach (var preset in _gameResources.FontPresets)
                _gameDefinedList.Add(CreateRow(preset.FontResourceId));

            if (_gameData.ValidLevel)
                foreach (var resource in _gameData.Level.Resources.Fonts.Values)
                    _userDefinedList.Add(CreateRow(resource.FontResourceId));
        }

        private Button CreateRow(FontResourceId fontResourceId)
        {
            // A level's font resource whose file failed to load has no id entry at all, so the row
            // names it as missing instead of throwing the whole picker away.
            var name = fontResourceId.IsUserDefined()
                ? _registryManager.TryGetResourceId_Font(fontResourceId, out var resourceId)
                    ? _resourceManager.GetUri(resourceId)
                    : "(not loaded)"
                : _registryManager.Fonts.TryGetFont(fontResourceId, out var font) ? font.name : "?";
            // Licensing is shown only for game-defined fonts: a level's own font is described by
            // its ResourceMeta record, which the author edits on the Metadata tab.
            var licensing = fontResourceId.IsGameDefined()
                && _gameResourceMeta.TryGet(ResourceType.Font, fontResourceId.value, out var entry)
                ? $" - {LicensingDisplayUtils.GetGameResourceSummary(entry)}"
                : string.Empty;

            var button = new Button(() => Pick(fontResourceId)) { text = $"{name} ({fontResourceId}){licensing}" };
            button.AddToClassList("btn1");
            button.style.marginTop = 2;
            button.style.marginBottom = 2;
            button.style.fontSize = 20;
            if (fontResourceId == _currentFontResourceId)
                button.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            return button;
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(FontResourceId fontResourceId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(fontResourceId);
        }
    }
}
