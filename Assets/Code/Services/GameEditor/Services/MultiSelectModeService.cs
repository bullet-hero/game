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
    // Sticky, and that is the entire reason it exists rather than "hold Shift". A finger has no
    // modifier key, so on touch there is no gesture that means "and this one too" - the mode
    // supplies one by making an ordinary tap additive for as long as it is on. Shift and Ctrl keep
    // working unchanged on desktop; they are folded into the same AdditiveClick answer so no view
    // reads a keyboard modifier directly any more.
    //
    // It deliberately depends on NOTHING that can reach a selection service. The dependency chain
    // runs MultiSelectModeService -> EditorInputCameraView -> SelectionService -> PrefabModeService,
    // so taking a selection service (or PrefabModeService) here would close a VContainer cycle. The
    // two rules that need to read selection state - leave the mode when nothing is selected any
    // more, leave it when Prefab Mode opens - are wired from EditorView instead, which already
    // holds every piece involved.

    /// <summary>
    /// Whether an ordinary click adds to the selection instead of replacing it. Entered by
    /// Ctrl-clicking or long-pressing a hierarchy row / timeline clip / the viewport, left through
    /// the toolbar button, Escape, or the selection emptying.
    /// </summary>
    public class MultiSelectModeService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly ScreenPanel _panel;
        private readonly GameData _gameData;

        private readonly Subject<bool> _modeChanged = new();
        private readonly CompositeDisposable _disposables = new(2);

        // Two different questions, and conflating them is what made the toolbar button lie.
        // IsActive is the mode itself - entered by a gesture, left by an explicit action.
        // IsMultiSelectNow is whether it APPLIES to the click happening right now, which under
        // MultiSelectRequiresHold additionally depends on Ctrl being held at this instant.
        public bool IsActive { get; private set; }

        // A mode entered by a gesture that had no modifier to offer - a long press. It ignores
        // MultiSelectRequiresHold, and has to: a finger has no Ctrl, so gating it there would leave
        // touch entering a mode that never applies to anything.
        private bool _sticky;

        /// <summary> Fires whenever <see cref="IsActive"/> changes. </summary>
        public IObservable<bool> ModeChanged => _modeChanged;

        // Ctrl by default, and Shift is deliberately NOT what it ships on: UI Toolkit's own TreeView
        // already owns shift-click as RANGE select, and a modifier that means "toggle this one" in
        // five places and "take everything between" in a sixth is worse than one that means the same
        // thing everywhere. The player may still rebind it - to Shift included, which is their call
        // to make and not one the shipped default should make for them.
        /// <summary> The modifier that means "and this one too". </summary>
        public bool ModifierHeld => _keybindings.IsHeld(ShortcutId.EditorMultiSelect);

        /// <summary>
        /// Whether multi-selection applies to the click happening right now. Releasing Ctrl while
        /// <see cref="BH.SDK.Models.SettingGroups.GameEditorSettings.Selection.MultiRequiresHold"/> is on
        /// turns this false WITHOUT leaving the mode or clearing anything - what was already picked
        /// stays picked, only the next plain click replaces it. Turn that setting off (Settings >
        /// Game Editor) and the mode applies on its own, modifier or not.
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
