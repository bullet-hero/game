using System;
using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.Services.Shared;
using BH.Services.Shared.Elements;
using BH.Services.Shared.Utils;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Edits the one mask every fold surface resolves the middle rung (Partial) against. It edits a SETTING:
    // DebounceSave plus GameData.SettingsChanged (reaches ExpansionService), no Apply button. Also editable
    // in Settings > Game Editor > Interface; neither is master.

    /// <summary> The editor-side editor of the partial expansion mask. </summary>
    public class ExpansionMaskView : View
    {
        private readonly GameData _gameData;
        private readonly FileLoaderService _fileLoader;
        private readonly KeybindingsService _keybindings;
        private readonly ILocalizedText _text;

        private readonly VisualElement _toggles;
        private readonly Button _close;

        private readonly AsyncRunner _saveRunner;
        private readonly CompositeDisposable _disposables = new(4);

        private EnumMaskEditor<ObjectTypeMask> _editor;
        private IDisposable _cancelDisposable;

        public ExpansionMaskView(GameData gameData, FileLoaderService fileLoader,
            KeybindingsService keybindings, ILocalizedText text, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _fileLoader = fileLoader;
            _keybindings = keybindings;
            _text = text;

            _toggles = Root.Q<VisualElement>("expansion-mask-toggles");
            _close = Root.Q<Button>("close");

            _saveRunner = new AsyncRunner(SaveSettings);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);

            _editor = new EnumMaskEditor<ObjectTypeMask>(_toggles, () => Mask, Write, LabelOf,
                binaryReadout: true);
            _editor.AddTo(_disposables);

            // The toggles are built once and spell their own labels, so a language change has to
            // rebuild them - the same forced refresh the frame hierarchy's camera row takes.
            _text.LanguageChanged.Subscribe(_ => Rebuild()).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the same shape every
        // other modal in this folder uses.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _editor?.Refresh();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
        }

        private ObjectTypeMask Mask
        {
            get => _gameData.Settings.GameEditor.Interface.ExpansionMask;
            set => _gameData.Settings.GameEditor.Interface.ExpansionMask = value;
        }

        private void Write(ObjectTypeMask value)
        {
            Mask = value;
            _saveRunner.CallAsync();
        }

        private void Rebuild()
        {
            _editor?.Dispose();
            _editor = new EnumMaskEditor<ObjectTypeMask>(_toggles, () => Mask, Write, LabelOf,
                binaryReadout: true);
        }

        // enum_object-type-mask_<member>, derived rather than authored - EnumKeys is the same
        // derivation every localized dropdown in the project reads its choices through.
        private string LabelOf(ObjectTypeMask value)
            => _text.GetOr(EnumKeys.Key(value), MaskBits.Humanize(value.ToString()));

        private async UniTask SaveSettings(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: token);

            _gameData.SettingsChanged();
        }
    }
}
