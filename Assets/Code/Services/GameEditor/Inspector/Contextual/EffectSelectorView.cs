using System;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;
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
    /// Modal Effect picker - same Game-defined/User-defined split as ThemeSelectorView, but listed
    /// full-width (one row per effect) rather than a grid, since effects have no single-swatch
    /// preview (unlike Theme's color grid or Texture's image) to justify a fixed-width cell - just
    /// a name+id label, same as ThemeSelectorView's cells. Game-defined entries come from
    /// GameResources.EffectDataPresets (name = the ScriptableObject's own asset name); user-defined
    /// entries come from Level.Resources.Effects (name = EffectData.Name). "+ New Effect" creates a
    /// brand new user-defined resource (LevelEffectsService.AddEffect, same as LevelEffectsView's
    /// own Add button) and immediately picks it, skipping the extra "create then reopen this picker
    /// to select it" round trip.
    /// </summary>
    public class EffectSelectorView : View
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;
        private readonly LevelEffectsService _effectsService;

        private readonly VisualElement _gameDefinedGrid;
        private readonly VisualElement _userDefinedGrid;
        private readonly Button _add;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private Action<EffectId> _onPicked;
        private EffectId _currentEffectId = EffectId.Null;

        public EffectSelectorView(GameData gameData, GameResources gameResources, EditorSettings editorSettings,
            LevelEffectsService effectsService, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _editorSettings = editorSettings;
            _effectsService = effectsService;

            _gameDefinedGrid = Root.Q<VisualElement>("effect-selector-gamedefined-grid");
            _userDefinedGrid = Root.Q<VisualElement>("effect-selector-userdefined-grid");
            _add = Root.Q<Button>("effect-selector-add");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _add.SubscribeCallback<ClickEvent>(OnAddClicked).AddTo(_disposables);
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
            _currentEffectId = EffectId.Null;
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();
        }

        /// <summary> Opens the picker, highlighting currentEffectId's cell if it's in the grid (no highlight otherwise), invoking onPicked with the chosen EffectId once, or never if cancelled/closed. </summary>
        public void Open(EffectId currentEffectId, Action<EffectId> onPicked)
        {
            _currentEffectId = currentEffectId;
            _onPicked = onPicked;
            Rebuild();
            Show();
        }

        private void Rebuild()
        {
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();

            foreach (var preset in _gameResources.EffectDataPresets)
                _gameDefinedGrid.Add(CreateCell(preset.EffectId, preset.name));

            if (_gameData.ValidLevel)
                foreach (var effectData in _gameData.Level.Resources.Effects.Values)
                    _userDefinedGrid.Add(CreateCell(effectData.EffectId, effectData.Name));
        }

        private VisualElement CreateCell(EffectId effectId, string name)
        {
            var cell = new VisualElement();
            cell.style.flexGrow = 1;
            cell.style.width = new StyleLength(Length.Percent(100));
            cell.style.marginTop = 2;
            cell.style.marginBottom = 2;
            cell.style.alignItems = Align.FlexStart;
            cell.style.paddingTop = 6;
            cell.style.paddingBottom = 6;
            cell.style.paddingLeft = 8;
            if (effectId == _currentEffectId)
                cell.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            var label = string.IsNullOrEmpty(name) ? "(unnamed)" : name;
            var nameLabel = new Label($"{label} ({effectId.value})") { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("text1");
            nameLabel.style.fontSize = 18;
            nameLabel.style.whiteSpace = WhiteSpace.Normal;
            nameLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            cell.Add(nameLabel);

            cell.RegisterCallback<ClickEvent>(_ => Pick(effectId));
            return cell;
        }

        private void OnAddClicked(ClickEvent evt)
        {
            var effectId = _effectsService.AddEffect("New Effect");
            Pick(effectId);
        }
        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(EffectId effectId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(effectId);
        }
    }
}
