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
    // Every keyboard shortcut in the game, in one service, resolved from UserSettings.Keybindings on
    // top of ShortcutCatalog's shipped defaults. It replaced a wrapper over the project-wide
    // InputActionAsset, and three things about that replacement are decisions rather than mechanics:
    //
    // POLLING, NOT ACTIONS. InputActionRebindingExtensions.ApplyBindingOverride can change a
    // binding's path but cannot turn a single binding into a OneModifier/TwoModifiers composite - so
    // "let the player put a modifier on Beat Tap" is impossible for as long as a shortcut is an
    // InputAction. Matching Keyboard.current ourselves removes the question, and it is the shape
    // ControlBindings already has for the gameplay side.
    //
    // EXACT MODIFIERS ON A PRESS, SUBSET ON A HOLD. Ctrl+Shift+P must not also fire whatever sits on
    // Ctrl+P, and a bare T must not fire while Ctrl is down - exactness is what removes any need for
    // a longest-match tie-break, since at most one binding can match a frame. A held modifier
    // refines a gesture that is already happening (Ctrl+wheel pans whether or not Shift is also
    // down), so it compares as a subset. See ShortcutBinding.
    //
    // UNIRX, NOT HAND-ROLLED SUBSCRIBE METHODS. The service this replaced returned a disposable that
    // removed the handler from an internal CompositeDisposable and never actually detached it - so
    // every Show() of a modal added another live Escape handler and Hide()'s Dispose() did nothing.
    // A Subject's Subscribe returns a real unsubscribe by construction, which is the only reason
    // that bug class cannot come back.
    //
    // One thing deliberately stays an InputAction, because Keyboard.current cannot express it: Cancel
    // is bound to the */{Cancel} USAGE and therefore resolves per device (Esc, a pad's East button, an
    // XR menu button). It is not in the rebindable catalog - "rebind Back" is not a request anyone
    // makes. Interact (the avatar's manual blink) used to be the second, and is gone: its pad button
    // is a dash now, like every pad button but Start and Select.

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

        // THE SCREEN CHANGES, THE SERVICE DOES NOT. This is app-wide (one panel, one dispatcher), so
        // "which screen is up" is state rather than a constructor argument: `RootChildService` sets
        // it as its screen loads and puts it back to Global as that screen unloads. Global is the
        // resting state on purpose - between two screens no screen-specific shortcut may fire.
        //
        // Subscriptions are NOT touched here. A screen's views subscribe in their own Initialize and
        // release in their own Dispose, and a stream nobody is left subscribed to costs nothing; what
        // the context decides is only which entries are polled.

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

        // CANCEL HAS TWO KINDS OF SUBSCRIBER, and collapsing them into one broadcast is what let a
        // single press close two things at once. A WINDOW is something Back closes - a screen, a
        // modal, a tool window - and only the TOPMOST one may answer: the level screen and the
        // credits modal drawn over it are both subscribed while that modal is open, and a broadcast
        // closed the modal and the screen underneath it in the same press. An OBSERVER merely
        // watches the press go by - the interface sound, the editor's escape hatch, multi-select -
        // and every one of those still runs.
        //
        // ManagedMode.Window hid the defect rather than avoiding it: a window-mode view puts the
        // screen below it into `display: none`, whose HideImpl disposes that screen's subscription.
        // Every View-mode modal in the game - and there are several - was closing its host with it.
        //
        // THE FOCUS GUARD IS ASKED ONCE PER PRESS RATHER THAN ONCE PER SUBSCRIBER, which is a fix
        // and not a tidy-up: each subscription used to ask it, so the first handler released the
        // focused field and returned, and the second found nothing focused any more and closed the
        // screen. Escape out of a search field therefore closed the screen exactly as it had before
        // the guard was written.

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

            // Registered whether or not the action resolved. A missing `Cancel` means nothing ever
            // dispatches, which is already the whole of the consequence; refusing the subscription
            // as well made the two cases differ in a second, invisible way - `HasCancelWindow` would
            // answer false with a modal open - and put the dispatch out of reach of any test.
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

        // SPLIT OFF TICK SO THE GUARD BELOW CAN BE TESTED WITHOUT A KEYBOARD. Everything above this
        // line is the engine's - a device, its per-frame edges, a modifier read - and none of it can
        // be produced in EditMode without the Input System's own test framework and a reference to
        // it. What is worth pinning is not "does f11 arrive" but "what happens when a handler
        // changes the world mid-dispatch", and that needs a predicate, not a device.
        internal void DispatchPress(Func<string, bool> isPressed)
        {
            // A HANDLER MAY REBUILD THIS LIST WHILE IT IS BEING WALKED, and everything about that is
            // legitimate: a shortcut that writes a setting raises OnSettingsChanged, one that opens
            // another screen has its RootChildService push a ShortcutContext, and both end in
            // Rebuild - which Clears the very list this foreach holds an enumerator over. F11 is the
            // shipped example (FullscreenToggleService writes UserSettings.Graphics.Display), and it
            // threw `Collection was modified` out of Tick on every press, once per frame, taking the
            // whole keyboard down with it - nothing after the throw dispatches, including the Escape
            // that would close the error window it raises.
            //
            // A SNAPSHOT WOULD BE THE WRONG FIX rather than a costlier one: the entries after the
            // rebuild belong to the state that no longer exists - the old screen's context, the old
            // bindings - so firing them is exactly what must not happen. Stopping is the correct
            // answer, and it costs at most one dropped shortcut in the frame where another one
            // changed the world underneath it.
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