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
    // Makes the game playable with a pad or keyboard alone: one service, one question - which subtree
    // owns navigation now (NavigationScan answers it). Focus that leaves the layer is bounced back, never
    // disabled away. What Unity lacks and the traps: Docs/Architecture/UI_NAVIGATION.md

    /// <summary>
    /// Confines focus navigation to the active layer, seeds the first focus, and decides whether the
    /// focus ring is drawn at all.
    /// </summary>
    public class UINavigationService : ITickable, IDisposable
    {
        // Re-resolved every frame: a modal is shown by writing display, with no event to subscribe to.
        private const bool ResolveEveryFrame = true;

        // One line per layer change: "nothing took focus" has look-alike causes.
        private const bool LogLayerChanges = true;

        // One line per directional move (origin, choice, candidate counts); a ToggleButtonGroup row refuses
        // to walk sideways and nothing explained it on paper.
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

        // Frames a focus request survives: Focus() on an undisplayed element does nothing and says
        // nothing, and a screen is shown a frame before it is laid out.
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

        // Ring DRAWN (focus-visible, cleared by mouse movement) and player NAVIGATING are two facts;
        // merging them cost the result screen all its buttons. Docs/Architecture/UI_NAVIGATION.md
        private bool _navigatedThisSession;

        /// <summary> The subtree navigation is confined to, or null while nothing claims one. </summary>
        public VisualElement ActiveLayer => _activeLayer;

        /// <summary> Fires whenever <see cref="ActiveLayer"/> becomes a different element. </summary>
        public IObservable<VisualElement> LayerChanged => _layerChanged;

        /// <summary> Whether the focus ring is currently drawn - this project's focus-visible. </summary>
        public bool NavigationVisible => _navigationVisible;

        // The PANEL root, not screen-host: the trap must disable one host while the other holds focus.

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

        // A ring without being a layer (the editor's search windows): the class and nothing else, since a
        // layer would confine focus. The element may be detached; the class survives reattachment.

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

        // Shoulders cycle the open tab from anywhere (generic over the active layer's TabView). Read off
        // the pad: ShortcutCatalog entries are Keyboard keys and a shoulder has none.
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

            // The ring class travels with the layer; the outgoing one is cleared unconditionally.
            _activeLayer?.RemoveFromClassList(NavigationScan.VisibleClass);

            _activeLayer = resolved;
            _layerKnown = true;

            ApplyNavigationVisible(resolved);

            // The outgoing layer's focus is always given up: the panel restores it on repaint and throws
            // an NRE. No layer means no focus: on Pause, every dash (South) pressed it. UI_NAVIGATION.md
            BlurFocus();

            // Both passes rewrite `tabIndex` on the layer's own elements, so they run before a
            // target is chosen - the answer depends on what they just made reachable.
            var fields = NavigationScan.ExcludeTextEntry(resolved);
            var tabs = NavigationScan.IncludeTabHeaders(resolved);

            // A screen does not open with a ring: the first MOVE seeds focus, unless the player has
            // navigated this session (a measured input, not plugged-in devices).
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

            // resolvedStyle, not the flag that produced the request: display resolves at the next
            // layout, and an unmeasured element is not focusable either.
            if (!NavigationScan.IsDisplayed(_pendingFocus)) return;
            if (_pendingFocus.layout.width <= 0f) return;

            var target = _pendingFocus;
            _pendingFocus = null;

            target.Focus();
        }

        // Scrolling is done here: UI Toolkit scrolls to focus only for its OWN collection views.
        private void OnFocusIn(FocusInEvent evt)
        {
            if (evt.target is not VisualElement focused) return;

            if (BounceOutsideFocus(focused)) return;

            ScrollIntoView(focused);
        }

        // _bouncing guards recursion (Focus() raises another FocusInEvent). A layer with no target of
        // its own is left alone, or focus is yanked into nowhere mid-scan.
        private bool BounceOutsideFocus(VisualElement focused)
        {
            if (_activeLayer == null || _bouncing) return false;

            // Focus legitimately leaves every layer when a dropdown opens, and bouncing it back is
            // what made a list impossible to use at all.
            if (IsDropdownOpen()) return false;

            // Only while navigating: a click outside means a stale layer, and bouncing fights the pointer.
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

        // Scrolling is done here, not by each list: only the tree holder can walk from focus to scroller.
        private static void ScrollIntoView(VisualElement focused)
        {
            for (var element = focused.parent; element != null; element = element.parent)
            {
                if (element is ScrollView scroll)
                {
                    // ScrollTo THROWS for an element outside the content container (scrollers, viewport);
                    // asked, not caught: an exception in a FocusInEvent handler kills the focus change.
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

        // The first move seeds focus (not the screen appearing), and that press is CONSUMED: otherwise
        // ScrollView.OnNavigationMove page-scrolls past the first item. Docs/Architecture/UI_NAVIGATION.md
        private void OnNavigationMove(NavigationMoveEvent evt)
        {
            // A focused text field owns every key, including WASD/arrows of UI/Navigate. Swallowed, not
            // returned from, or the engine's ring would act on it.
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

            // No layer: the move is SWALLOWED. The left stick generates moves, and the engine's ring
            // would focus the game screen's Pause button, which the next South (dash) presses.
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

            // Every direction is resolved here: geometry first, document order last (a settings page has
            // holes). Never reaches the ScrollView underneath, so nothing page-scrolls.
            var direction = ToDirection(evt.direction);
            if (direction == null)
            {
                Consume(evt);
                return;
            }

            var focused = FocusedElement();
            if (focused == null) return;

            // A focused slider owns its axis: IgnoreEvent alone, so it steps by the engine's own rule.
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

        // A pad's Submit raises only the clicked delegate, never a ClickEvent, so it is turned into a
        // click here, in the Capture phase (Button stops propagation). The two never both fire.
        // Docs/Architecture/UI_NAVIGATION.md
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

            // Submit acts on the navigation focus or on nothing: South is both dash and Submit, and focus
            // reaches stray elements from pointers, swaps and Unity's restore.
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

        // Tab.OnTabClicked listens for PointerDown, so the synthesised click does nothing: select the
        // tab through the public TabView.activeTab.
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

        // A mouse that has not MOVED must not clear the ring (some platforms send a move every frame);
        // touch is not a clearer either.
        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerType != PointerType.mouse) return;
            if (evt.deltaPosition.sqrMagnitude <= 0f) return;

            SetNavigationVisible(false);
        }

        // The class goes on the active layer and ring scopes, NEVER the panel root: a toggle re-matches
        // the whole subtree (119 ms per flip on the editor screen, where WASD toggles it constantly).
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

        // Quiet in the ordinary case: a Submit with nothing focused targets the panel root.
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