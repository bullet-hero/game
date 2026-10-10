using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Shared
{
    // Every shortcut, resolved from UserSettings.Keybindings over ShortcutCatalog defaults. POLLED, not
    // InputActions; EXACT modifiers on a press, SUBSET on a hold; UniRx Subjects, not hand-rolled subscribe
    // methods. Cancel stays an InputAction. Why: Docs/Architecture/KEYBINDINGS.md

    /// <summary>
    /// Resolves the player's shortcuts and dispatches them: a UniRx stream per shortcut id, a
    /// held-state read for modifier shortcuts, and a focus-scoped match for UI Toolkit key events.
    /// </summary>
    public class KeybindingsService : ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly VisualElement _uiRoot;

        /// <summary>This screen, plus Global - a shortcut nothing screen-specific owns is live
        /// everywhere.</summary>
        private ShortcutContext _context;

        private readonly InputAction _cancelAction;

        private readonly Dictionary<string, Subject<Unit>> _subjects = new(8);
        private readonly List<ShortcutEntry> _pressEntries = new(32);
        private readonly Subject<ShortcutBinding> _captured = new();

        // Two lists and a scratch one - see the block above SubscribeCancel for why Back has two
        // kinds of subscriber at all.
        private readonly List<Action> _cancelObservers = new(4);
        private readonly List<Action> _cancelWindows = new(4);
        private readonly List<Action> _cancelDispatch = new(8);

        private readonly IDisposable _cancelSubscription;

        private Dictionary<string, ShortcutBinding[]> _resolved;
        private bool _capturing;

        // Bumped by every Rebuild, read by Tick across a dispatch - see the guard there.
        private int _revision;

        public KeybindingsService(GameData gameData, ShortcutContext context, VisualElement uiRoot)
        {
            _gameData = gameData;
            _uiRoot = uiRoot;
            _context = context | ShortcutContext.Global;

            // Resolved here rather than in a field initializer on purpose: field initializers ran
            // before any test could construct this, which is what put ClipboardService and
            // MultiSelectModeService out of reach of EditMode entirely.
            var actions = InputSystem.actions;
            _cancelAction = actions != null ? actions.FindAction("Cancel") : null;

            // ONE subscription for every Back handler in the game, rather than one per subscriber:
            // which of them answers is decided here (see DispatchCancel), and it cannot be decided
            // by handlers that do not know about each other.
            _cancelSubscription = _cancelAction?.SubscribePerformed(OnCancelPerformed);

            Rebuild();

            if (_gameData != null) _gameData.OnSettingsChanged += OnSettingsChanged;
        }

        /// <summary> Every shortcut and what it currently answers to - what a settings screen reads
        /// to draw its rows and to look for conflicts. </summary>
        public IReadOnlyDictionary<string, ShortcutBinding[]> Resolved => _resolved;

        /// <summary> Whether the service is currently swallowing input to report a captured key
        /// instead of dispatching it. </summary>
        public bool IsCapturing => _capturing;

        // THE SCREEN CHANGES, THE SERVICE DOES NOT: RootChildService sets the context as its screen loads and
        // resets it to Global as it unloads (between screens no screen shortcut may fire). Subscriptions are
        // untouched; the context decides only which entries are polled.

        /// <summary> Points the dispatcher at a screen. </summary>
        public void SetContext(ShortcutContext context)
        {
            var resolved = context | ShortcutContext.Global;
            if (_context == resolved) return;

            _context = resolved;
            Rebuild();
        }

        #region Shortcuts

        /// <summary> Fires whenever <paramref name="shortcutId"/> is pressed on this screen. </summary>
        public IObservable<Unit> On(string shortcutId)
        {
            if (string.IsNullOrEmpty(shortcutId)) return Observable.Never<Unit>();

            if (_subjects.TryGetValue(shortcutId, out var subject)) return subject;

            subject = new Subject<Unit>();
            _subjects[shortcutId] = subject;
            return subject;
        }

        // A held shortcut is READ, never subscribed to: its whole job is to qualify something else
        // that is already happening - a wheel turn, a click - and an edge would arrive at the wrong
        // moment for both.

        /// <summary> Whether a held shortcut's keys are down right now. </summary>
        public bool IsHeld(string shortcutId)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;

            var bindings = GetBindings(shortcutId);
            if (bindings.Count == 0) return false;

            var held = ReadModifiers(keyboard);
            foreach (var binding in bindings)
            {
                if (!binding.MatchesSubset(held)) continue;
                if (binding.Key == Key.None) return true;
                if (keyboard[binding.Key].isPressed) return true;
            }

            return false;
        }

        // The focus-scoped half. A polled shortcut has no notion of which panel the author is
        // looking at, and the timelines' arrow keys need exactly that - so those handlers stay on
        // KeyDownEvent and ask this whether the key they got is the one the player bound.

        /// <summary> Whether a UI Toolkit key event is <paramref name="shortcutId"/>. </summary>
        public bool Matches(KeyDownEvent evt, string shortcutId)
        {
            if (evt == null) return false;

            var bindings = GetBindings(shortcutId);
            if (bindings.Count == 0) return false;

            var exact = !ShortcutCatalog.TryGet(shortcutId, out var entry) || entry.Kind == ShortcutKind.Press;
            var held = ReadModifiers(evt);

            foreach (var binding in bindings)
            {
                if (binding.Key == Key.None) continue;
                if (!ShortcutKeyCodes.TryGetKeyCode(binding.Key, out var code)) continue;
                if (evt.keyCode != code) continue;

                if (exact ? binding.MatchesExact(held) : binding.MatchesSubset(held)) return true;
            }

            return false;
        }

        /// <summary> What <paramref name="shortcutId"/> currently answers to. </summary>
        public IReadOnlyList<ShortcutBinding> GetBindings(string shortcutId)
        {
            if (shortcutId != null && _resolved.TryGetValue(shortcutId, out var bindings)) return bindings;
            return Array.Empty<ShortcutBinding>();
        }

        /// <summary> How the shortcut is printed on a menu or a command palette row. </summary>
        public string GetDisplay(string shortcutId) => ShortcutFormatter.Display(GetBindings(shortcutId));

        /// <summary> Re-resolves against the current settings. Called on its own when a settings
        /// screen edits the map without saving it yet. </summary>
        public void Rebuild()
        {
            var settings = _gameData?.Settings?.Keybindings ?? new KeybindingsSettings();
            _resolved = ShortcutResolver.Resolve(settings);

            _pressEntries.Clear();
            foreach (var entry in ShortcutCatalog.Entries)
            {
                if (entry.Kind != ShortcutKind.Press) continue;
                if ((entry.Contexts & _context) == 0) continue;
                _pressEntries.Add(entry);
            }

            _revision++;
        }

        #endregion

        #region Device-abstract actions

        // Cancel gets the focus guard the thirteen modals subscribing to it never had: Escape while
        // typing into a search field used to close the screen out from under the author. Two-stage
        // instead - the first press gives the field up, the second closes.

        // CANCEL HAS TWO KINDS OF SUBSCRIBER: a WINDOW (screen, modal, tool window) answers only when
        // TOPMOST, an OBSERVER (sound, escape hatch, multi-select) always runs. The focus guard is asked ONCE
        // PER PRESS, or the second subscriber closes the screen after the first released the field.

        /// <summary> Escape, a pad's Back button, an XR menu button - whatever this device calls
        /// "go back". Not rebindable, and deliberately not in the catalog. Every observer sees every
        /// press; see <see cref="SubscribeCancelWindow"/> for what actually closes. </summary>
        public IDisposable SubscribeCancel(Action handler) => AddCancel(_cancelObservers, handler);

        /// <summary> Back for something that CLOSES on it. Only the most recently subscribed of
        /// these runs, so a modal opened over a screen takes the press alone. </summary>
        public IDisposable SubscribeCancelWindow(Action handler) => AddCancel(_cancelWindows, handler);

        /// <summary> Whether anything is currently claiming Back as the thing it closes. </summary>
        public bool HasCancelWindow => _cancelWindows.Count > 0;

        /// <summary> Whether the Back press being dispatched right now came from a gamepad - its East
        /// button. False outside a dispatch. The game screen asks, because in play East is a dash and
        /// pausing is Start's job. </summary>
        public bool CancelFromGamepad { get; private set; }

        private IDisposable AddCancel(List<Action> handlers, Action handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            // Registered whether or not the action resolved, or HasCancelWindow answers false with a modal
            // open and dispatch is out of any test's reach.
            handlers.Add(handler);
            return Disposable.Create(() => handlers.Remove(handler));
        }

        private void OnCancelPerformed(InputAction.CallbackContext context)
        {
            CancelFromGamepad = context.control?.device is Gamepad;
            try
            {
                DispatchCancel();
            }
            finally
            {
                CancelFromGamepad = false;
            }
        }

        // Snapshot first, invoke after: a handler closing its own view disposes its subscription
        // from inside this loop, and the topmost window is decided before anything has run.
        internal void DispatchCancel()
        {
            if (TryReleaseFocus()) return;

            _cancelDispatch.Clear();
            _cancelDispatch.AddRange(_cancelObservers);
            if (_cancelWindows.Count > 0) _cancelDispatch.Add(_cancelWindows[^1]);

            foreach (var handler in _cancelDispatch) handler();
            _cancelDispatch.Clear();
        }

        #endregion

        #region Capture

        /// <summary> The key the player pressed while capturing, with its modifiers. </summary>
        public IObservable<ShortcutBinding> Captured => _captured;

        // Capture lives here rather than in the settings view because the service is the one thing
        // that both already ticks and must stop dispatching for the duration - a view cannot suppress
        // a shortcut it does not own.

        /// <summary> Swallow every shortcut and report the next key instead. </summary>
        public void BeginCapture() => _capturing = true;

        /// <summary> Back to dispatching. </summary>
        public void EndCapture() => _capturing = false;

        #endregion

        public void Tick()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (_capturing)
            {
                TickCapture(keyboard);
                return;
            }

            var held = ReadModifiers(keyboard);
            DispatchPress(id => IsPressed(keyboard, id, held));
        }

        // SPLIT OFF TICK so the guard below is testable without a keyboard: what is worth pinning is a
        // handler changing the world mid-dispatch.
        internal void DispatchPress(Func<string, bool> isPressed)
        {
            // A HANDLER MAY REBUILD THIS LIST WHILE IT IS WALKED (F11 writes Display, a screen swap pushes a
            // context). A SNAPSHOT WOULD BE THE WRONG FIX: later entries belong to a state that no longer
            // exists, so STOP, at the cost of one dropped shortcut.
            var revision = _revision;

            foreach (var entry in _pressEntries)
            {
                if (!_subjects.TryGetValue(entry.Id, out var subject)) continue;
                if (!isPressed(entry.Id)) continue;

                subject.OnNext(Unit.Default);

                // Returns BEFORE the enumerator's next MoveNext, which is what makes this a guard
                // rather than a report: the list may already have been cleared and refilled.
                if (_revision != revision) return;
            }
        }

        public void Dispose()
        {
            if (_gameData != null) _gameData.OnSettingsChanged -= OnSettingsChanged;

            _cancelSubscription?.Dispose();
            _cancelObservers.Clear();
            _cancelWindows.Clear();

            foreach (var subject in _subjects.Values) subject.Dispose();
            _subjects.Clear();

            _captured.Dispose();
        }

        private void OnSettingsChanged(SDK.Models.UserSettings settings) => Rebuild();

        private bool IsPressed(Keyboard keyboard, string shortcutId, ShortcutModifiers held)
        {
            foreach (var binding in GetBindings(shortcutId))
            {
                if (binding.Key == Key.None) continue;
                if (!binding.MatchesExact(held)) continue;
                if (keyboard[binding.Key].wasPressedThisFrame) return true;
            }

            return false;
        }

        private void TickCapture(Keyboard keyboard)
        {
            foreach (var control in keyboard.allKeys)
            {
                if (!control.wasPressedThisFrame) continue;

                // A modifier alone is never the captured key: the player is still on their way to
                // the one they mean. A shortcut that IS a modifier is bound from the row's own UI,
                // which knows it is asking for one.
                var key = control.keyCode;
                if (IsModifierKey(key)) continue;

                _captured.OnNext(new ShortcutBinding(key, ReadModifiers(keyboard)));
                return;
            }
        }

        private bool TryReleaseFocus()
        {
            if (_uiRoot == null) return false;
            if (!UIFocusUtils.IsEditingText(_uiRoot)) return false;

            (_uiRoot.panel?.focusController?.focusedElement as VisualElement)?.Blur();
            return true;
        }

        private static bool IsModifierKey(Key key) => key
            is Key.LeftCtrl or Key.RightCtrl
            or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt;

        private static ShortcutModifiers ReadModifiers(Keyboard keyboard)
        {
            var modifiers = ShortcutModifiers.None;

            if (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed)
                modifiers |= ShortcutModifiers.Ctrl;
            if (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
                modifiers |= ShortcutModifiers.Shift;
            if (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed)
                modifiers |= ShortcutModifiers.Alt;

            return modifiers;
        }

        private static ShortcutModifiers ReadModifiers(KeyDownEvent evt)
        {
            var modifiers = ShortcutModifiers.None;

            if (evt.ctrlKey) modifiers |= ShortcutModifiers.Ctrl;
            if (evt.shiftKey) modifiers |= ShortcutModifiers.Shift;
            if (evt.altKey) modifiers |= ShortcutModifiers.Alt;

            return modifiers;
        }
    }
}