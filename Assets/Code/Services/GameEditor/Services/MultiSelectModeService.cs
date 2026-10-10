using System;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using BH.Shared.Logging;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // Sticky: a finger has no modifier, so the mode makes an ordinary tap additive. It depends on NOTHING
    // that can reach a selection service (VContainer cycle via EditorInputCameraView -> SelectionService ->
    // PrefabModeService); the "leave when nothing is selected" rule is wired from EditorView.

    /// <summary>
    /// Whether an ordinary click adds to the selection. Entered by Ctrl-click or a long press; left through
    /// the toolbar button, Escape, or the selection emptying.
    /// </summary>
    public class MultiSelectModeService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly ScreenPanel _panel;
        private readonly GameData _gameData;

        private readonly Subject<bool> _modeChanged = new();
        private readonly CompositeDisposable _disposables = new(2);

        // IsActive is the mode; IsMultiSelectNow is whether it applies to THIS click (under
        // MultiSelectRequiresHold it also needs Ctrl held). Conflating them made the toolbar button lie.
        public bool IsActive { get; private set; }

        // A mode entered by a gesture that had no modifier to offer - a long press. It ignores
        // MultiSelectRequiresHold, and has to: a finger has no Ctrl, so gating it there would leave
        // touch entering a mode that never applies to anything.
        private bool _sticky;

        /// <summary> Fires whenever <see cref="IsActive"/> changes. </summary>
        public IObservable<bool> ModeChanged => _modeChanged;

        // Ctrl by default, not Shift: UI Toolkit's TreeView owns shift-click as RANGE select, and one
        // modifier meaning "toggle" everywhere beats a split. Rebindable.
        /// <summary> The modifier that means "and this one too". </summary>
        public bool ModifierHeld => _keybindings.IsHeld(ShortcutId.EditorMultiSelect);

        /// <summary>
        /// Whether multi-selection applies to THIS click (under MultiRequiresHold Ctrl must be held;
        /// releasing it keeps the mode).
        /// </summary>
        public bool IsMultiSelectNow =>
            IsActive && (_sticky || !RequiresHold || ModifierHeld);

        // Read live off UserSettings rather than cached: the author can flip it in the settings
        // screen without leaving the editor, and a cached copy would keep answering the old way
        // until the scope was rebuilt.
        private bool RequiresHold => _gameData.Settings.GameEditor.Selection.MultiRequiresHold;

        /// <summary>
        /// What every click policy asks instead of reading a modifier itself - see
        /// <see cref="EditorInputRoles.ResolveSelectionClick"/>.
        /// </summary>
        public bool AdditiveClick => IsMultiSelectNow || ModifierHeld;

        public MultiSelectModeService(KeybindingsService keybindings, ScreenPanel panel, GameData gameData)
        {
            _keybindings = keybindings;
            _panel = panel;
            _gameData = gameData;
        }

        public void Initialize()
        {
            // The guard stays even though SubscribeCancel now releases a focused field itself:
            // that only covers a TEXT field, and leaving the mode because the author pressed Escape
            // to abandon some other edit would still be a different action than the one they took.
            _keybindings.SubscribeCancel(() =>
            {
                if (UIFocusUtils.IsEditingText(_panel.Root)) return;
                Exit();
            }).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
            _modeChanged.Dispose();
        }

        /// <param name="sticky">True for a gesture with no modifier behind it (a long press) - such
        /// a mode ignores the MultiSelectRequiresHold setting.</param>
        public void Enter(bool sticky = false)
        {
            // Upgrading an already-active mode to sticky is allowed: long-pressing after a
            // modifier-click is the author asking for the mode to stop depending on the key.
            if (sticky) _sticky = true;
            if (IsActive) return;

            IsActive = true;
            // BHLogger.Log<MultiSelectModeService>($"Enter multi-select mode (sticky={_sticky})");
            _modeChanged.OnNext(true);
        }
        public void Exit()
        {
            if (!IsActive) return;
            IsActive = false;
            _sticky = false;
            // BHLogger.Log<MultiSelectModeService>("Exit multi-select mode");
            _modeChanged.OnNext(false);
        }
        public void Toggle()
        {
            if (IsActive) Exit();
            else Enter(sticky: true); // an explicit toggle has no gesture behind it to read a modifier from
        }
    }
}
