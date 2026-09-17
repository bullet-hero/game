using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared.Controls;
using BH.Services.Shared.UI;
using BH.Services.Shared.Utils;
using BH.Shared.Logging;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Makes the whole game playable with a gamepad or a keyboard alone. It is ONE service rather
    // than four because all four things it does reduce to the same question: which subtree owns
    // navigation right now. `Services.Shared`'s `NavigationScan` answers that question and the
    // "what should it focus" one; this type owns the panel and acts on the answers.
    //
    // WHAT UNITY ALREADY DOES, so none of it is reimplemented here. `InputSystem_Actions`' UI map is
    // the project-wide asset, `DefaultEventSystem` drives the panel (there is no `EventSystem` in
    // the scene and none is wanted), and `UI/Navigate` carries both sticks, the d-pad, WASD and the
    // arrows. The panel's focus ring is `NavigateFocusRing`, a real geometric 2D search, so "which
    // element is left of this one" is never our question. Even this project's offscreen render
    // texture changes nothing: navigation events are FOCUS-based rather than position-based, and
    // `SendFocusBasedEvent` walks `GetSortedPlayerPanels` when no panel holds focus yet - so a pad
    // steers the UI with no pointer having ever touched it.
    //
    // WHAT UNITY DOES NOT DO, which is the whole of this file:
    //
    //   - Nothing ever takes the FIRST focus, so a stick press has nothing to move from.
    //   - The ring spans the entire panel and walks straight out of an open modal into the screen
    //     underneath. `Focusable.excludeFromFocusRing` is `internal`, `NavigateFocusRing` is
    //     `internal` and `FocusController.focusRing` has no setter, so the ring cannot be scoped by
    //     any supported API at all.
    //   - A focus ring drawn for a mouse player is noise. `.nav-visible` is this project's
    //     `focus-visible`; `Style.uss` records which rules sit under it and why.
    //   - Focus moving inside a ScrollView does not bring the focused element into view.
    //
    // THE BOUNDARY IS ENFORCED BY PUTTING FOCUS BACK, NOT BY DISABLING WHAT IS OUTSIDE IT, and that
    // is a correction rather than a preference. `SetEnabled(false)` on everything but the active
    // layer looks perfect on paper - `NavigateFocusRing.IsActive` reads `enabledInHierarchy`, so a
    // disabled subtree really does leave the ring - and it was measured as harmless before it
    // shipped. THE MEASUREMENT WAS WRONG: it was taken on a DETACHED element, to which no
    // stylesheet applies, and Unity's own default runtime theme carries fifteen `:disabled` rules.
    // Attached, every screen behind an overlay went visibly grey. It also broke what it did not
    // dim: while an ordinary screen was the active layer the whole of `overlay-host` was disabled,
    // so Settings, the loading screen and the error window were dead the moment anything tried to
    // open one - a button press that appeared to do nothing at all.
    //
    // So nothing is ever disabled here. `FocusInEvent` bubbles to this root for every focus change,
    // wherever it came from, and focus that lands outside the active layer is pushed back to the
    // layer's own first target. The cost is honest and worth stating: this is a bounce rather than
    // a fence, so a move whose geometry points at something outside simply comes back instead of
    // finding the nearer thing inside. That is a worse ring than a real one and a far better one
    // than a UI that greys itself out.

    /// <summary>
    /// Confines focus navigation to the active layer, seeds the first focus, and decides whether the
    /// focus ring is drawn at all.
    /// </summary>
    public class UINavigationService : ITickable, IDisposable
    {
        // Re-resolved every frame, for the reason `SafeAreaService` gives about its own walk: a
        // modal is shown by writing `display` on a view's root, and there is no event to subscribe
        // to for nine of the eleven overlays - they are registered unmanaged and never reach
        // `ViewManager` at all. The walk stops at the first layer on each branch, so it visits a
        // handful of elements rather than the tree.
        private const bool ResolveEveryFrame = true;

        // One line per layer change, carrying what it resolved and what it aimed at. "Nothing took
        // focus" has several causes that look identical on screen - a layer with nothing navigable
        // in it yet, a subtree still `display: none`, a screen that forgot the class - and the line
        // says which.
        private const bool LogLayerChanges = true;

        // WHERE A DIRECTIONAL MOVE ACTUALLY WENT, and it is on because guessing has stopped
        // converging: a row of `ToggleButtonGroup` buttons on the level screen refuses to walk
        // sideways, and neither the collected order nor the geometry explains it on paper - both
        // answer correctly against the same controls built in a test (`NavigationControlsTests`).
        // The line carries everything that decides the answer: the origin and its rectangle, what
        // was chosen, and how many targets each of the two passes had to choose from. One press is
        // one line, so a handful of presses settles it.
        private void LogMove(NavDirection direction, VisualElement from, VisualElement to, VisualElement scope)
        {
            if (LogMoves)
                BHLogger.Log($"{direction} from {Detail(from)} {from.worldBound} -> {Detail(to)}" +
                             $" (scope {Detail(scope)} {CountNavigable(scope)}, " +
                             $"layer {CountNavigable(_activeLayer)})",
                    null, nameof(UINavigationService));
        }

        private static int CountNavigable(VisualElement container)
        {
            if (container == null) return 0;

            var collected = new List<VisualElement>();
            NavigationScan.Collect(container, collected);
            return collected.Count;
        }

        private static string Detail(VisualElement element)
            => element == null ? "<none>" : $"{element.GetType().Name}'{element.name}'";

        // One line per submit that had a real element under it and was refused anyway - see
        // LogDeclinedSubmit. Silent for the ordinary case, which is every dash of every run.
        private const bool LogDeclinedSubmits = true;

        // One line per directional move, saying where it went and what it had to choose from - see
        // LogMove. Temporary: it is on to settle one open report and comes off with it.
        private const bool LogMoves = true;

        // How long a focus request survives before it is dropped with a warning. The trap recorded
        // in `EditorPanelsService.ApplyPendingFocus` is why a request exists at all: `Focus()` on an
        // element whose `resolvedStyle.display` is still `None` "does nothing and reports nothing
        // either", and a screen is shown a frame before it is laid out. Thirty frames is long enough
        // for a level browser to finish its first scan and short enough that a genuinely unfocusable
        // layer is reported while the author still remembers what they opened.
        private const int PendingFocusFrames = 30;

        private readonly List<VisualElement> _roots = new();
        private readonly List<VisualElement> _ringScopes = new();
        private readonly Subject<VisualElement> _layerChanged = new();

        /// <summary>Guards the re-entry a bounce's own <c>Focus()</c> would otherwise cause.</summary>
        private bool _bouncing;

        private VisualElement _activeLayer;
        private bool _layerKnown;

        private VisualElement _pendingFocus;
        private int _pendingFrames;

        private bool _navigationVisible;

        // WHETHER THE RING IS DRAWN AND WHETHER THE PLAYER NAVIGATES ARE TWO FACTS, and collapsing
        // them cost the result screen every one of its buttons. `_navigationVisible` is
        // focus-visible: a mouse MOVEMENT clears it, because a ring left behind after a click is
        // noise. This one is "the player has been steering the UI with something other than a
        // pointer", and a mouse twitch does not stop that being true - so a player who finished a
        // run on a pad still gets the result screen focused, and the first stick press shows the
        // ring where it already is rather than spending itself seeding one.
        private bool _navigatedThisSession;

        /// <summary> The subtree navigation is confined to, or null while nothing claims one. </summary>
        public VisualElement ActiveLayer => _activeLayer;

        /// <summary> Fires whenever <see cref="ActiveLayer"/> becomes a different element. </summary>
        public IObservable<VisualElement> LayerChanged => _layerChanged;

        /// <summary> Whether the focus ring is currently drawn - this project's focus-visible. </summary>
        public bool NavigationVisible => _navigationVisible;

        // The PANEL root rather than `screen-host`, and it has to be: a modal in `overlay-host` is a
        // navigation layer as much as a screen is, and the trap has to be able to disable one host
        // while the other holds what is focused. It is also the element `.portrait`/`.landscape`
        // live on, for the same "one ancestor both hosts share" reason.

        /// <summary> Registers the panel root - the element every screen and every overlay hangs
        /// under, and the one every event this service listens for passes through. </summary>
        public void Register(VisualElement root)
        {
            if (root == null) return;
            if (_roots.Contains(root)) return;

            _roots.Add(root);

            root.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            root.RegisterCallback<FocusInEvent>(OnFocusIn);
        }

        /// <summary> Undoes <see cref="Register"/>, leaving the element as it was found. </summary>
        public void Unregister(VisualElement root)
        {
            if (root == null) return;
            if (!_roots.Remove(root)) return;

            root.UnregisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            root.UnregisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
            root.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            root.UnregisterCallback<FocusInEvent>(OnFocusIn);
        }

        // A SURFACE THAT DRAWS A RING WITHOUT BEING A NAVIGATION LAYER, which is the one case the
        // active layer does not cover. The editor's search palette and picker walk their results
        // with the keyboard and light `.nav-visible .search-cell--focused`, but they deliberately
        // carry no `nav-layer`: the editor is not navigable, and making them layers would start
        // confining focus and seeding it. Registering the window's own root gives it the class and
        // nothing else.
        //
        // The element need not be attached. Both windows set `View.DetachWhenHidden`, and a class
        // written onto a detached subtree is still on it when it comes back.

        /// <summary> Adds <paramref name="scope"/> to the elements carrying
        /// <see cref="NavigationScan.VisibleClass"/> alongside the active layer. </summary>
        public void RegisterRingScope(VisualElement scope)
        {
            if (scope == null) return;
            if (_ringScopes.Contains(scope)) return;

            _ringScopes.Add(scope);
            ApplyNavigationVisible(scope);
        }

        /// <summary> Undoes <see cref="RegisterRingScope"/>, leaving the element as it was found. </summary>
        public void UnregisterRingScope(VisualElement scope)
        {
            if (scope == null) return;
            if (!_ringScopes.Remove(scope)) return;

            scope.RemoveFromClassList(NavigationScan.VisibleClass);
        }

        public void Tick()
        {
            if (ResolveEveryFrame) ResolveLayer();

            ApplyPendingFocus();
            TickTabShoulders();
        }

        // WALKING TO THE TAB STRIP AND BACK FOR EVERY TAB IS WHAT A PAD PLAYER WILL NOT DO, so the
        // shoulders cycle the open tab from anywhere on the screen - the convention every console
        // settings menu already uses.
        //
        // Read straight off the pad rather than added to `ShortcutCatalog`, and that is forced
        // rather than chosen: every catalog entry resolves to a `UnityEngine.InputSystem.Key`
        // matched against `Keyboard.current`, and a shoulder button has no representation there at
        // all. `ControlBindings` is where every other pad binding in this project is read, so it is
        // read the same way here.
        //
        // Generic on purpose - it asks the ACTIVE LAYER for a TabView and names no screen. Settings
        // is the only screen with tabs today; the next one gets this for free.
        private void TickTabShoulders()
        {
            if (_activeLayer == null) return;

            var pad = Gamepad.current;
            if (pad == null) return;

            var back = ControlBindings.WasPressed(GamepadButtonMask.LeftShoulder, pad);
            var forward = ControlBindings.WasPressed(GamepadButtonMask.RightShoulder, pad);
            if (!back && !forward) return;

            var view = _activeLayer.Q<TabView>();
            if (view == null || view.childCount == 0) return;

            SetNavigationVisible(true);

            // Wrapping, because a strip is a ring: the alternative is a player holding a shoulder
            // against the last tab wondering whether the button is broken.
            var count = view.childCount;
            var next = (view.selectedTabIndex + (forward ? 1 : -1) + count) % count;
            view.selectedTabIndex = next;
        }

        public void Dispose()
        {
            for (var i = _roots.Count - 1; i >= 0; i--) Unregister(_roots[i]);
            for (var i = _ringScopes.Count - 1; i >= 0; i--) UnregisterRingScope(_ringScopes[i]);

            _activeLayer?.RemoveFromClassList(NavigationScan.VisibleClass);

            _roots.Clear();
            _layerChanged.Dispose();
        }

        #region The active layer

        private void ResolveLayer()
        {
            VisualElement resolved = null;

            foreach (var root in _roots)
            {
                var found = NavigationScan.FindLayer(root);
                if (found != null) resolved = found;
            }

            if (_layerKnown && ReferenceEquals(resolved, _activeLayer)) return;

            // THE RING CLASS TRAVELS WITH THE LAYER - SetNavigationVisible records why it is not on
            // the panel root any more. The outgoing layer is cleared unconditionally: it usually
            // stays in the tree behind whatever replaced it, and a class left on it would go on
            // lighting a ring around what it still has focused.
            _activeLayer?.RemoveFromClassList(NavigationScan.VisibleClass);

            _activeLayer = resolved;
            _layerKnown = true;

            ApplyNavigationVisible(resolved);

            // THE OUTGOING LAYER'S FOCUS IS ALWAYS GIVEN UP, whatever replaces it. A focused element
            // goes away with the screen that owned it, and the panel then tries to restore focus to
            // it on its next repaint (`FocusController.SetFocusToLastFocusedElement`) - which throws
            // a NullReferenceException from deep inside the layout store, at a moment that has
            // nothing to do with the screen swap that caused it.
            //
            // NO LAYER MEANS NO FOCUS AT ALL, and that is also what makes a running level playable
            // with a pad. `game-screen` deliberately claims no layer: its only button is Pause, and
            // while focus sat on it EVERY submit pressed it - and submit on a pad is the SOUTH
            // button, which `GamepadControlsSettings.DashButtons` ships as the dash. Dashing opened
            // the pause menu. Back is a device-abstract Cancel and needs no focus, so a screen that
            // is played rather than navigated simply holds none.
            BlurFocus();

            // Both passes rewrite `tabIndex` on the layer's own elements, so they run before a
            // target is chosen - the answer depends on what they just made reachable.
            var fields = NavigationScan.ExcludeTextEntry(resolved);
            var tabs = NavigationScan.IncludeTabHeaders(resolved);

            // A SCREEN DOES NOT OPEN WITH A FOCUS RING ON IT. For a player on a mouse a ring
            // appearing by itself is noise on every window, so the first focus waits for the first
            // navigation - `OnNavigationMove` seeds it, and the ring appears where the player just
            // asked for it rather than before they asked for anything.
            //
            // `_navigationVisible` is what keeps that from costing a pad player a press per screen:
            // once they have moved a stick, it stays on until a mouse actually moves, so every
            // screen after the first opens focused. It IS the "which device is being used" answer
            // this needs - measured on real input rather than on which devices are plugged in,
            // which is the same distinction `ControlDeviceResolver` draws for the avatar.
            if (_navigatedThisSession) RequestFocus(NavigationScan.FindFirstTarget(resolved));
            else _pendingFocus = null;

            if (LogLayerChanges)
                BHLogger.Log($"layer '{Describe(resolved)}', focus target '{Describe(_pendingFocus)}'" +
                             $", {fields} field(s) excluded, {tabs} tab header(s) included",
                    null, nameof(UINavigationService));

            _layerChanged.OnNext(resolved);
        }

        #endregion

        #region Focus

        /// <summary> Focuses <paramref name="target"/> once it is actually displayed, or drops the
        /// request with one line if it never becomes so. </summary>
        public void RequestFocus(VisualElement target)
        {
            _pendingFocus = target;
            _pendingFrames = target == null ? 0 : PendingFocusFrames;
        }

        // Through the panel's own focus controller rather than by remembering what was focused: the
        // element may already be gone with the screen that owned it, and the controller is the one
        // thing that always knows.
        private void BlurFocus()
        {
            foreach (var root in _roots)
                (root.panel?.focusController?.focusedElement as VisualElement)?.Blur();
        }

        /// <summary> Re-resolves the active layer's own first target and focuses it. What a view
        /// calls once it has filled itself in. </summary>
        public void RefocusActiveLayer() => RequestFocus(NavigationScan.FindFirstTarget(_activeLayer));

        private void ApplyPendingFocus()
        {
            if (_pendingFocus == null) return;

            if (_pendingFrames-- <= 0)
            {
                BHLogger.LogWarning($"nothing focusable appeared in '{Describe(_pendingFocus)}' within " +
                                    $"{PendingFocusFrames} frames - a pad cannot start on this screen",
                    null, nameof(UINavigationService));

                _pendingFocus = null;
                return;
            }

            // `resolvedStyle` rather than the flag that produced the request, for the reason
            // `EditorPanelsService.ApplyPendingFocus` records: `display` is written by a view's Show
            // but only resolves at the next layout, and `Focus()` on an undisplayed element does
            // nothing and reports nothing either. The width test is the layout half of the same
            // question - an element displayed but not yet measured is not focusable either.
            if (!NavigationScan.IsDisplayed(_pendingFocus)) return;
            if (_pendingFocus.layout.width <= 0f) return;

            var target = _pendingFocus;
            _pendingFocus = null;

            target.Focus();
        }

        // Scrolling is done here rather than by each list for the reason the ring itself is: the
        // element that moved focus is not the element that has to scroll, and only something holding
        // the whole tree can walk from one to the other. UI Toolkit brings a focused element into
        // view for its OWN collection views and for nothing else, so a settings tab or a level grid
        // scrolls only because of this.
        private void OnFocusIn(FocusInEvent evt)
        {
            if (evt.target is not VisualElement focused) return;

            if (BounceOutsideFocus(focused)) return;

            ScrollIntoView(focused);
        }

        // The boundary, and the whole of it. `_bouncing` is not defensive tidiness: `Focus()` raises
        // another FocusInEvent through this same handler, so without it a focus that cannot be
        // satisfied inside the layer recurses until the stack gives out.
        //
        // Doing nothing when the layer has no target of its own is deliberate. A layer that is
        // displayed but not yet filled in - a level browser mid-scan - would otherwise have focus
        // yanked out of whatever the player was on and dropped nowhere at all.
        private bool BounceOutsideFocus(VisualElement focused)
        {
            if (_activeLayer == null || _bouncing) return false;

            // Focus legitimately leaves every layer when a dropdown opens, and bouncing it back is
            // what made a list impossible to use at all.
            if (IsDropdownOpen()) return false;

            // ONLY WHILE NAVIGATING. A mouse click is a direct statement about where the player
            // wants to be, and a click landing outside the active layer means the layer was stale
            // rather than that the player made a mistake - bouncing there would fight the pointer
            // for control of its own press. The boundary exists for a directional move, which has
            // no such intent behind it.
            if (!_navigationVisible) return false;
            if (focused == _activeLayer || _activeLayer.Contains(focused)) return false;

            var target = NavigationScan.FindFirstTarget(_activeLayer);
            if (target == null || ReferenceEquals(target, focused)) return false;

            _bouncing = true;
            try
            {
                target.Focus();
            }
            finally
            {
                _bouncing = false;
            }

            return true;
        }

        // Scrolling is done here rather than by each list for the reason the boundary is: the
        // element that moved focus is not the element that has to scroll, and only something holding
        // the whole tree can walk from one to the other. UI Toolkit brings a focused element into
        // view for its OWN collection views and for nothing else, so a settings tab or a level grid
        // scrolls only because of this.
        private static void ScrollIntoView(VisualElement focused)
        {
            for (var element = focused.parent; element != null; element = element.parent)
            {
                if (element is ScrollView scroll)
                {
                    // ScrollTo THROWS for an element that is not under the content container, and
                    // being under the ScrollView is not the same thing: its scrollers, its own
                    // viewport and anything a screen adds beside the content are all descendants
                    // that it refuses. Asked here rather than caught, because this runs inside focus
                    // dispatch - an exception thrown from a FocusInEvent handler takes the rest of
                    // that focus change with it, which is what made Settings and the level browser
                    // stop responding at all rather than merely fail to scroll.
                    if (scroll.contentContainer != null && scroll.contentContainer.Contains(focused))
                        scroll.ScrollTo(focused);

                    return;
                }

                // Never past the layer that owns the focus: a ScrollView further up belongs to a
                // screen this focus is not in.
                if (element.ClassListContains(NavigationScan.LayerClass)) return;
            }
        }

        #endregion

        #region The ring's visibility

        // THE FIRST MOVE IS WHAT SEEDS THE FOCUS, rather than the screen appearing. Two things fall
        // out of taking it here, and both were defects when the focus was seeded on the layer change
        // instead:
        //
        //   - A screen no longer opens with a ring on it for a player who is holding a mouse.
        //   - A ScrollView no longer scrolls a whole page on the first press. `ScrollView
        //     .OnNavigationMove` page-scrolls when it finds nothing focusable in the direction of
        //     travel, and with no focus anywhere inside it there is nothing to find - so the very
        //     press that should have picked the first item scrolled past it instead. Seeding the
        //     focus and CONSUMING that press puts the ring on the first item and moves nothing else.
        private void OnNavigationMove(NavigationMoveEvent evt)
        {
            // A FOCUSED TEXT FIELD OWNS EVERY KEY, INCLUDING THE ONES `UI/Navigate` IS BOUND TO. That
            // map carries WASD and the arrows alongside the stick, so typing a name generated a
            // navigation move per keystroke and the ring walked off the field mid-word - on a
            // Russian layout every other letter is one of them. The event is swallowed rather than
            // returned from: the engine's own ring would otherwise act on what we declined, which is
            // the same reason every other branch here consumes. Nothing is lost by it - a text field
            // reads its caret keys from `KeyDownEvent` and never from a navigation event.
            if (IsEditingText())
            {
                Consume(evt);
                return;
            }

            _navigatedThisSession = true;
            SetNavigationVisible(true);

            // An open dropdown list brings its own navigation and lives outside every layer - see
            // `NavigationScan.IsDropdownOpen`. Standing aside is the whole handling it needs.
            if (IsDropdownOpen()) return;

            // NO LAYER MEANS THE MOVE IS SWALLOWED, not merely ignored, and that is what finally
            // stopped a dash from opening the pause menu. `UI/Navigate` is bound to the left stick,
            // so WALKING generates navigation moves - and while a running level claims no layer,
            // returning early here left the engine's own ring free to act on them and put focus on
            // the one button the game screen has. The next South press then pressed it, which is
            // exactly why standing still and dashing was fine and walking and dashing was not.
            if (_activeLayer == null)
            {
                Consume(evt);
                return;
            }

            // The first move seeds the focus rather than moving it. Consumed for the same reason:
            // the engine's ring would otherwise also act on this press, from a focus that does not
            // exist yet - which is how a ScrollView page-scrolled underneath the seeding.
            if (!FocusedInsideActiveLayer())
            {
                var first = NavigationScan.FindFirstTarget(_activeLayer);
                if (first == null) return;

                RequestFocus(first);
                Consume(evt);
                return;
            }

            // EVERY DIRECTION IS RESOLVED HERE, by geometry first and document order only as a last
            // resort. Owning the whole move is the point: it never reaches the ScrollView
            // underneath, so nothing page-scrolls behind the ring.
            //
            // Geometry is what a row needs and a column needs equally - the level browser's filter
            // chips lie side by side, and pressing Down there has to LEAVE the row rather than walk
            // along it, which is exactly what an earlier document-order pass got wrong. Document
            // order is kept for the case geometry genuinely cannot answer: a settings page has holes
            // where a text field used to be, and "nothing directly below" must still move somewhere
            // rather than stall.
            var direction = ToDirection(evt.direction);
            if (direction == null)
            {
                Consume(evt);
                return;
            }

            var focused = FocusedElement();
            if (focused == null) return;

            // A FOCUSED SLIDER OWNS ITS OWN AXIS, and the event is left to it - `IgnoreEvent` alone
            // rather than `Consume`, so the ring stands down while the control still receives the
            // move and changes its value by the engine's own step. Reimplementing that step here
            // would be a second answer to a question UI Toolkit already answers.
            if (NavigationScan.OwnsDirection(_activeLayer, focused, direction.Value))
            {
                ((VisualElement)evt.currentTarget).focusController?.IgnoreEvent(evt);
                return;
            }

            // The scrolling container the focus is in gets asked first - see
            // `NavigationScan.FindScrollScope` for why geometry alone gets a scrolled list wrong.
            var scope = NavigationScan.FindScrollScope(_activeLayer, focused);

            var next = (scope == null ? null : NavigationScan.FindInDirection(scope, focused, direction.Value))
                       ?? NavigationScan.FindInDirection(_activeLayer, focused, direction.Value)
                       ?? NavigationScan.FindAdjacent(_activeLayer, focused,
                           direction.Value is NavDirection.Down or NavDirection.Right);

            LogMove(direction.Value, focused, next, scope);

            // Nothing either way is the end of the list, and the move is consumed regardless so the
            // ScrollView never gets to page past it.
            if (next != null) next.Focus();

            Consume(evt);
        }

        // Next/Previous (Tab and Shift+Tab) are deliberately not mapped: they mean "the next thing
        // in order" rather than a direction, and this project has never bound them to anything.
        private static NavDirection? ToDirection(NavigationMoveEvent.Direction direction) => direction switch
        {
            NavigationMoveEvent.Direction.Up => NavDirection.Up,
            NavigationMoveEvent.Direction.Down => NavDirection.Down,
            NavigationMoveEvent.Direction.Left => NavDirection.Left,
            NavigationMoveEvent.Direction.Right => NavDirection.Right,
            _ => null,
        };

        // The shape `UIFocusUtils.DisableFocusNavigation` already proved: stopping propagation alone
        // leaves the panel's own default handling to run afterwards, and `IgnoreEvent` is what tells
        // the focus controller this one is spent.
        private static void Consume(NavigationMoveEvent evt)
        {
            evt.StopPropagation();
            ((VisualElement)evt.currentTarget).focusController?.IgnoreEvent(evt);
        }

        /// <summary> Whether UI Toolkit focus is inside a field that takes raw keyboard text, on any
        /// registered root. </summary>
        private bool IsEditingText()
        {
            foreach (var root in _roots)
                if (UIFocusUtils.IsEditingText(root))
                    return true;

            return false;
        }

        private bool IsDropdownOpen()
        {
            foreach (var root in _roots)
                if (NavigationScan.IsDropdownOpen(root))
                    return true;

            return false;
        }

        private VisualElement FocusedElement()
        {
            foreach (var root in _roots)
                if (root.panel?.focusController?.focusedElement is VisualElement focused)
                    return focused;

            return null;
        }

        private bool FocusedInsideActiveLayer()
        {
            foreach (var root in _roots)
            {
                if (root.panel?.focusController?.focusedElement is not VisualElement focused) continue;
                if (focused == _activeLayer || _activeLayer.Contains(focused)) return true;
            }

            return false;
        }

        // A GAMEPAD'S SUBMIT IS NOT A CLICK, AND ALMOST NOTHING IN THIS PROJECT NOTICES. Measured on
        // a live panel rather than reasoned about: `Button.OnNavigationSubmit` calls
        // `Clickable.SimulateSingleClick`, which calls `Clickable.Invoke`, which raises the `clicked`
        // DELEGATE and nothing else. A `ClickEvent` is synthesised by the engine only from a
        // PointerDown/PointerUp pair, so it never happens for a pad at all - and this project
        // registers 361 `ClickEvent` handlers against 25 uses of `clicked`. Submit therefore played
        // the click SOUND (the sound router listens for the navigation event) and did nothing else,
        // on all but a handful of buttons in the game.
        //
        // So the event is turned into a click here, once, rather than by rewriting 361 call sites
        // into a second convention that only exists for one input device. Capture phase on purpose:
        // `Button.OnNavigationSubmit` stops propagation, so a bubble-phase handler would never see
        // the events that matter most.
        //
        // Both fire for a Button, and that is not a double action: the two mechanisms are disjoint -
        // a synthesised `ClickEvent` does not reach `clicked`, and `SimulateSingleClick` does not
        // reach `ClickEvent` (both measured). An element carrying BOTH kinds of handler would act
        // twice; none outside the editor does, and the editor does not navigate.
        private void OnNavigationSubmit(NavigationSubmitEvent evt)
        {
            // Space is `UI/Submit` as well as a character, so typing one into a field also pressed
            // whatever the synthesised click below would have found. Same swallow as the move above,
            // and for the same reason.
            if (IsEditingText())
            {
                evt.StopPropagation();
                ((VisualElement)evt.currentTarget).focusController?.IgnoreEvent(evt);
                return;
            }

            _navigatedThisSession = true;
            SetNavigationVisible(true);

            if (evt.target is not VisualElement target) return;

            // SUBMIT ACTS ON THE NAVIGATION FOCUS OR ON NOTHING AT ALL, and that invariant is what
            // finally closes the dash-opens-the-pause-menu report rather than another guess at how
            // focus reached the Pause button. A running level claims no layer (see ResolveLayer), so
            // there is no navigation focus to submit to - and South is both this project's dash and
            // the device-abstract Submit, so anything focusable the engine's own ring managed to
            // land on was one dash away from being pressed. The previous fix swallowed the MOVES
            // that put focus there, which is necessary and, on its own, not sufficient: focus
            // arrives from a pointer, from a screen swap and from Unity restoring what it last had.
            //
            // The editor loses nothing by this. It is not navigable by design, and the two screens
            // that ARE - its settings and the level's - carry `nav-layer`, so submit works there and
            // only there.
            if (_activeLayer == null || (target != _activeLayer && !_activeLayer.Contains(target)))
            {
                LogDeclinedSubmit(target);
                return;
            }

            if (TrySelectTab(target)) return;

            using var click = ClickEvent.GetPooled();
            click.target = target;
            target.SendEvent(click);
        }

        // A TAB HEADER LISTENS FOR `PointerDownEvent`, NOT FOR A CLICK - `Tab.OnTabClicked` takes
        // one directly - so the synthesised click above reaches it and does nothing at all
        // (measured: `selectedTabIndex` did not move). Rather than synthesising a pointer press,
        // which would be inventing a device that is not there, the selection is made through
        // `TabView.activeTab` - the same public property the screen's own code uses.
        private static bool TrySelectTab(VisualElement target)
        {
            var tab = target as Tab ?? target.GetFirstAncestorOfType<Tab>();
            if (tab == null) return false;

            // Only the strip, never the tab's CONTENT: everything inside an open tab is an ordinary
            // control whose submit means what it always meant.
            if (!ReferenceEquals(target, tab.tabHeader) && !tab.tabHeader.Contains(target)) return false;

            var view = tab.GetFirstAncestorOfType<TabView>();
            if (view == null) return false;

            view.activeTab = tab;
            return true;
        }

        // A mouse that has not MOVED must not clear the ring: some platforms deliver a
        // PointerMoveEvent every frame whether or not the pointer went anywhere, and a pad player
        // whose desk is bumped would lose the ring. Touch is deliberately not a clearer either - a
        // phone with a pad attached is an ordinary setup, and a touch usually lands on the game
        // rather than on the UI.
        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerType != PointerType.mouse) return;
            if (evt.deltaPosition.sqrMagnitude <= 0f) return;

            SetNavigationVisible(false);
        }

        // THE CLASS GOES ON THE ACTIVE LAYER AND ON THE REGISTERED RING SCOPES, NEVER ON THE PANEL
        // ROOT, and that is a cost decision rather than a tidying. `EnableInClassList` raises
        // `VersionChangeType.StyleSheet`, which UI Toolkit answers by re-matching every selector
        // against every element of the changed element's WHOLE SUBTREE - so writing it on the root
        // re-styled the entire panel. The editor screen is five figures of elements
        // (`View.DetachWhenHidden` carries the census), and the toggle churns there worst of all:
        // `UI/Navigate` is bound to WASD, so steering the preview avatar raised a move per keystroke
        // while every mouse movement cleared the class again - measured at 119 ms of UpdateStyle per
        // flip, with nothing on screen changing at all, since the editor claims no layer.
        //
        // Every `.nav-visible` rule is a DESCENDANT selector (`Style.uss`), so any ancestor of the
        // ring serves; what matters is only that it is the smallest one. For a navigable screen that
        // is its layer, and the two editor search windows register themselves - see RegisterRingScope.
        private void SetNavigationVisible(bool visible)
        {
            if (_navigationVisible == visible) return;
            _navigationVisible = visible;

            ApplyNavigationVisible(_activeLayer);
            foreach (var scope in _ringScopes) ApplyNavigationVisible(scope);
        }

        private void ApplyNavigationVisible(VisualElement element)
            => element?.EnableInClassList(NavigationScan.VisibleClass, _navigationVisible);

        #endregion

        // WHERE A STRAY FOCUS CAME FROM, and it is worth a line because the answer was guessed at
        // three times before the gate above made the guess irrelevant. It stays quiet in the
        // ordinary case: a submit with nothing focused targets the panel root, which is every dash
        // of every run, and only a submit that had a real element under it prints.
        private void LogDeclinedSubmit(VisualElement target)
        {
            if (LogDeclinedSubmits && target?.parent != null)
                BHLogger.Log($"submit on '{Describe(target)}' declined - outside the active layer " +
                             $"'{Describe(_activeLayer)}'", null, nameof(UINavigationService));
        }

        private static string Describe(VisualElement element)
        {
            if (element == null) return "<none>";

            return string.IsNullOrEmpty(element.name) ? element.GetType().Name : element.name;
        }
    }
}