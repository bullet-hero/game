using System;
using BH.Core;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Enum;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal Ease picker - mirrors ColliderSelectorView's grid/cell/Open/Pick pattern, one cell
    /// per GameResources.EasePresets entry, each rendering its baked curve via EasePreviewCanvas
    /// instead of a texture/triangle preview.
    /// </summary>
    public class EaseSelectorView : View
    {
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _grid;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private Action<EaseType> _onPicked;
        private EaseType _currentEase;

        public EaseSelectorView(GameResources gameResources, EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameResources = gameResources;
            _editorSettings = editorSettings;

            _grid = Root.Q<VisualElement>("ease-selector-grid");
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
            _grid.Clear();
        }

        /// <summary> Opens the picker, highlighting currentEase's cell, invoking onPicked with the chosen EaseType once, or never if cancelled/closed. </summary>
        public void Open(EaseType currentEase, Action<EaseType> onPicked)
        {
            _currentEase = currentEase;
            _onPicked = onPicked;
            Rebuild();
            Show();
        }

        private void Rebuild()
        {
            _grid.Clear();
            foreach (var preset in _gameResources.EasePresets)
                _grid.Add(CreateCell(preset));
        }

        private VisualElement CreateCell(EasePresetScriptable preset)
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
            if (preset.Ease == _currentEase)
                cell.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            var preview = new EasePreviewCanvas(_editorSettings);
            preview.style.width = Length.Percent(100);
            preview.style.height = Length.Percent(100);
            preview.SetPoints(preset.Points);
            cell.Add(preview);

            var nameLabel = new Label(preset.Ease.ToString()) { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("text1");
            nameLabel.style.position = Position.Absolute;
            nameLabel.style.left = 2;
            nameLabel.style.bottom = 2;
            nameLabel.style.fontSize = 10;
            nameLabel.style.color = Color.white;
            nameLabel.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            nameLabel.style.paddingLeft = 2;
            nameLabel.style.paddingRight = 2;
            cell.Add(nameLabel);

            cell.RegisterCallback<ClickEvent>(_ => Pick(preset.Ease));
            return cell;
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(EaseType ease)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(ease);
        }
    }
}
