using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Services.Shared.Utils;
using BH.Shared.Logging;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using JetBrains.Annotations;
using UniRx;
using Unity.Collections;
using UnityEngine.UIElements;
using VContainer.Unity;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Services
{
    // THE LEFT PANEL HAS NO TABS AT ALL, and the one-member enum that used to name its only tab is
    // gone with them. It was kept on the grounds that a one-tab TabView costs only a header band -
    // which was the wrong way round: that band is 75 points off the top of the panel, permanently,
    // to draw one caption that the panel's own header row already carries, and "where a second tab
    // would go next" had been true for as long as nobody wanted one. The hierarchy is the panel.
    public enum RightPanelTab
    {
        Object = 0,
        Keyframe = 1,
        Effect = 2,
        Audio = 3,
        Prefab = 4,
        Beat = 5
    }

    public enum BottomPanelTab
    {
        Level = 0,
        Local = 1,
        Audio = 2,
        Events = 3,
        Prefab = 4
    }

    /// <summary>
    /// Single source of truth for "what part of the editor UI is currently active/visible" -
    /// left/right/bottom panel open state + which tab each TabView has selected, plus whether the
    /// two full-screen settings screens (LevelSettingsView/EditorSettingsView - they cover the
    /// whole EditorView while shown) are up. Previously the panel open/close plumbing lived
    /// scattered inside EditorView and nothing at all tracked tab selection or the settings
    /// screens - pulled out here so other systems (loop-range computation, tab-focus below, and
    /// whatever the events/audio timelines need later) have one place to read from instead of
    /// reaching into EditorView's private fields.
    ///
    /// Sub-views nested inside LevelSettingsView/EditorSettingsView (LevelMetadataView,
    /// EditorLevelsView, ...) don't get separate tracking here - SimpleUITK's View.IsVisible is
    /// already public on every one of them, so any caller already holding that reference can check
    /// activity directly without this service's help.
    ///
    /// State is polled once a frame (ITickable) rather than event-driven for panel-open/tab-index/
    /// screen-visibility - TabView/View expose no change events this codebase already trusts, and
    /// a single frame of latency on a UI navigation flag is imperceptible; ReactiveProperty only
    /// actually emits when a polled value changes, so this stays cheap.
    /// </summary>
    public class EditorPanelsService : IInitializable, IDisposable, ITickable
    {
        private readonly GameData _gameData;
        private readonly FrameSpanContextService _spanContext;
        private readonly PlayData _playData;
        private readonly EditorSettings _editorSettings;
        private readonly SelectionService _objectSelection;
        private readonly KeySelectionService _keySelection;
        private readonly AudioSelectionService _audioSelection;
        private readonly LevelSettingsView _levelSettingsView;
        private readonly EditorSettingsView _editorSettingsView;

        private readonly VisualElement _container;
        private readonly VisualElement _mainPanel;
        private readonly VisualElement _topPanel;
        private readonly VisualElement _containerPanel;
        private readonly VisualElement _timelinePanel;

        private readonly Panel _leftPanel;
        private readonly Panel _rightPanel;
        private readonly Panel _bottomPanel;

        private readonly VisualElement _leftContent;
        private readonly TabView _rightTabView;
        private readonly TabView _bottomTabView;

        // A right-panel tab is available exactly when its own placeholder is hidden - the tab's owning
        // view already decides that, and asking it here keeps ONE condition per tab instead of a
        // second copy of "is there anything to inspect" that can disagree with what the tab shows.
        // Index-aligned with RightPanelTab, which is also the TabView's own index space.
        private readonly VisualElement[] _rightTabPlaceholders;
        private readonly VisualElement _rightPanelPlaceholder;

        // A Tab's header lives in the TabView's header container, not inside the Tab, so it can only
        // be reached by its USS class. Resolved once, and if the count doesn't match the tabs (a
        // future UI Toolkit renaming this class), the feature turns itself off instead of guessing.
        private const string TabHeaderClass = "unity-tab__header";
        private VisualElement[] _rightTabHeaders;
        private bool[] _rightTabAvailable;

        // One per TabView, built here because this is what already holds the three of them. Only the
        // bottom one names an overlay: the timeline tabs are the ones carrying a row of tool buttons
        // over their own header - see TabHeaderScroll for what that reserves and why.
        private readonly TabHeaderScroll[] _tabHeaderScrolls = new TabHeaderScroll[2];

        /// <summary> The tool-button block each timeline tab lays over the tab header. </summary>
        private const string TimelineButtonsName = "timeline-buttons";

        private readonly CompositeDisposable _disposables = new(8);

        // SelectionService.OnAdd fires both for a genuine new selection AND for
        // SelectionService.ReaffirmSelection() re-emitting OnAdd for whatever is ALREADY
        // selected after every LevelEditor operation (including a plain keyframe value edit,
        // which touches no selection at all) - the two are indistinguishable from the event
        // alone, so this tracks what was already known selected to tell them apart and only
        // switch tabs on the genuine case.
        private readonly HashSet<ObjectId> _knownSelectedObjects = new();

        // The panel whose active tab is to be focused once it is actually on screen, and the TabView
        // the tab is read off. Never more than one: a second toggle before the first has landed is
        // the author changing their mind.
        private Panel _pendingFocusPanel;
        private TabView _pendingFocusTabView;

        // The left panel's stand-in for the line above: it has no TabView to read an active tab off
        // any more, so the element to focus is known outright at the toggle rather than resolved at
        // the tick. Exactly one of the two is ever set.
        private VisualElement _pendingFocusElement;

        /// <summary> The tab a caller asked for, held until that tab can answer for itself -
        /// <see cref="PanelTabRequest"/>'s own header is why it has to be. </summary>
        private readonly PanelTabRequest _rightTabRequest = new(grace: 2);

        public ReactiveProperty<bool> LeftPanelOpen { get; } = new();
        public ReactiveProperty<bool> RightPanelOpen { get; } = new();
        public ReactiveProperty<bool> BottomPanelOpen { get; } = new();

        // "Minimize all" (input-panel button next to mute) - Windows "show desktop" semantics:
        // first press snapshots which of the 3 panels are open right now and closes all of them;
        // second press restores exactly that snapshot, or opens all 3 if the snapshot was "none
        // open" (restoring nothing would be a no-op, which isn't a useful "un-minimize" action).
        public ReactiveProperty<bool> PanelsMinimized { get; } = new();
        private bool _savedLeftOpen;
        private bool _savedRightOpen;
        private bool _savedBottomOpen;

        public ReactiveProperty<RightPanelTab> RightTab { get; } = new(RightPanelTab.Object);
        public ReactiveProperty<BottomPanelTab> BottomTab { get; } = new(BottomPanelTab.Local);

        public ReactiveProperty<bool> LevelSettingsActive { get; } = new();
        public ReactiveProperty<bool> EditorSettingsActive { get; } = new();

        /// <summary> False while a full-screen settings screen covers EditorView. </summary>
        public bool IsEditorViewActive => !LevelSettingsActive.Value && !EditorSettingsActive.Value;

        public bool IsLocalTimelineActive => BottomPanelOpen.Value && BottomTab.Value == BottomPanelTab.Local;
        public bool IsLevelTimelineActive => BottomPanelOpen.Value && BottomTab.Value == BottomPanelTab.Level;
        public bool IsPrefabTimelineActive => BottomPanelOpen.Value && BottomTab.Value == BottomPanelTab.Prefab;

        /// <summary> EditorStyle.uss class that holds an open left panel's handle off its edge. </summary>
        private const string HandleInsetClass = "panel-handle--inset";

        public EditorPanelsService(GameData gameData, PlayData playData, EditorSettings editorSettings,
            SelectionService objectSelection, KeySelectionService keySelection, AudioSelectionService audioSelection,
            FrameSpanContextService spanContext,
            LevelSettingsView levelSettingsView, EditorSettingsView editorSettingsView, VisualElement root)
        {
            _gameData = gameData;
            _spanContext = spanContext;
            _playData = playData;
            _editorSettings = editorSettings;
            _objectSelection = objectSelection;
            _keySelection = keySelection;
            _audioSelection = audioSelection;
            _levelSettingsView = levelSettingsView;
            _editorSettingsView = editorSettingsView;

            _container = root.Q<VisualElement>("container");
            _mainPanel = root.Q<VisualElement>("main-panel");
            _topPanel = root.Q<VisualElement>("top-panel");
            _containerPanel = root.Q<VisualElement>("container-panel");
            _timelinePanel = root.Q<VisualElement>("timeline-panel");

            _leftPanel = new Panel(root, "left-panel", "left-panel-handle", PanelEdge.Left);
            _rightPanel = new Panel(root, "right-panel", "right-panel-handle", PanelEdge.Right);
            _bottomPanel = new Panel(root, "bottom-panel", "bottom-panel-handle", PanelEdge.Bottom);

            _leftContent = root.Q<VisualElement>("frame-hierarchy-panel");
            _rightTabView = root.Q<TabView>("right-panel-tabview");
            _bottomTabView = root.Q<TabView>("bottom-panel-tabview");

            _rightTabPlaceholders = new[]
            {
                root.Q<VisualElement>("inspector-object-placeholder"), // Object
                root.Q<VisualElement>("keyframe-placeholder"), // Keyframe
                root.Q<VisualElement>("effect-placeholder"), // Effect
                root.Q<VisualElement>("audio-placeholder"), // Audio
                root.Q<VisualElement>("prefab-mode-placeholder"), // Prefab
                root.Q<VisualElement>("inspector-beat-placeholder"), // Beat
            };
            _rightPanelPlaceholder = root.Q<VisualElement>("right-panel-placeholder");
            _rightTabAvailable = new bool[_rightTabPlaceholders.Length];
        }

        public void Initialize()
        {
            _tabHeaderScrolls[0] = new TabHeaderScroll(_rightTabView);

            // The one strip in the editor whose every tab carries an icon, and the one that runs out
            // of room first - it shares its band with the timeline's tool buttons. See TabStripFit.
            _tabHeaderScrolls[1] = new TabHeaderScroll(
                _bottomTabView, TimelineButtonsName, compactToIcons: true);

            BindHandle(_leftPanel);
            BindHandle(_rightPanel);
            BindHandle(_bottomPanel);

            _leftPanel.Close();
            _rightPanel.Close();
            _bottomPanel.Close();
            UpdatePanelSizes();
            PanelsMinimized.Value = true; // the editor opens with everything closed - say so

            _objectSelection.OnAdd.Subscribe(OnObjectSelectionAdd).AddTo(_disposables);
            _objectSelection.OnRemove.Subscribe(id => _knownSelectedObjects.Remove(id)).AddTo(_disposables);
            _keySelection.OnAdd.Subscribe(_ => SelectRightPanelTab(RightPanelTab.Keyframe)).AddTo(_disposables);
            _audioSelection.OnAdd.Subscribe(_ => SelectRightPanelTab(RightPanelTab.Audio)).AddTo(_disposables);
        }

        // A click toggles WITH the animation while everything else in this service opens a panel
        // instantly, and the split is deliberate: the animation exists to show the author what
        // their own gesture did to the panel, and a panel that appears because a keyframe was
        // selected has no gesture behind it to narrate.
        private void BindHandle(Panel panel)
        {
            if (panel.Handle == null) return;

            // The Button's own manipulator is REMOVED, and that is what makes a swipe possible at
            // all: `Clickable` captures the pointer on its own, so the handle's second capture made
            // UI Toolkit announce the first one as lost - a `PointerCaptureOutEvent` arriving one
            // event after the press, which the gesture correctly read as "someone took this from
            // me" and ended. Every move after it was ignored, so a handle could be clicked and
            // never dragged. It costs nothing visually: `.btn1` styles `:hover` and `:focus`, both
            // of which the element answers by itself, and no `:active`.
            panel.Handle.clickable = null;

            panel.Gesture = new PanelSwipeHandle(panel.Handle, panel.Edge != PanelEdge.Bottom,
                onClick: () => SetPanelOpen(panel, !panel.IsOpen, animated: true),
                onPress: () => BeginDrag(panel),
                onDrag: travel => Drag(panel, travel),
                onRelease: () => EndDrag(panel));
        }

        private void OnObjectSelectionAdd(ObjectId objectId)
        {
            if (!_knownSelectedObjects.Add(objectId))
                return; // already known - a ReaffirmSelection ping, not a new selection
            SelectRightPanelTab(RightPanelTab.Object);
        }

        // THE THREE SELECTION SUBSCRIPTIONS GO THROUGH THIS AND NOTHING ELSE DOES, which is the whole
        // of UserSettings.GameEditor.Interface.SelectionAutoOpenActive: a selection may always CHOOSE
        // the right panel's tab, and opens a closed panel only while the author has asked it to. Tab
        // and open are two decisions, and only the second one costs the viewport its width - so the
        // setting gates the second and leaves the first alone, which is what makes opening the panel
        // by hand afterwards still land on what was just picked.
        //
        // Every other caller of SetRightPanelTab is a gesture aimed AT the panel - the inspector's own
        // "Parameters"/"To object" buttons, entering Prefab Mode, a click on a beat clip - and goes on
        // opening it. A setting that swallowed those would make three buttons do nothing.
        private void SelectRightPanelTab(RightPanelTab tab)
        {
            if (_gameData.Settings.GameEditor.Interface.SelectionAutoOpenActive)
            {
                SetRightPanelTab(tab);
                return;
            }

            _rightTabRequest.Request((int)tab);
            _rightTabView.selectedTabIndex = (int)tab;
        }

        public void Dispose()
        {
            foreach (var scroll in _tabHeaderScrolls) scroll?.Dispose();

            _leftPanel.Dispose();
            _rightPanel.Dispose();
            _bottomPanel.Dispose();
            _disposables.Dispose();
            LeftPanelOpen.Dispose();
            RightPanelOpen.Dispose();
            BottomPanelOpen.Dispose();
            RightTab.Dispose();
            BottomTab.Dispose();
            LevelSettingsActive.Dispose();
            EditorSettingsActive.Dispose();
            PanelsMinimized.Dispose();
        }

        public void Tick()
        {
            // Unscaled, and it is the level clock that makes that worth saying: the editor
            // simulates while paused and plays at whatever speed the transport is set to, and a
            // panel sliding shut is neither of those things.
            AnimatePanels(UnityEngine.Time.unscaledDeltaTime);

            LeftPanelOpen.Value = _leftPanel.IsOpen;
            RightPanelOpen.Value = _rightPanel.IsOpen;
            BottomPanelOpen.Value = _bottomPanel.IsOpen;

            ApplyPendingFocus();

            UpdateRightTabAvailability(); // may move the selection, so it runs before RightTab is read

            RightTab.Value = (RightPanelTab)_rightTabView.selectedTabIndex;
            BottomTab.Value = (BottomPanelTab)_bottomTabView.selectedTabIndex;

            LevelSettingsActive.Value = _levelSettingsView.IsVisible;
            EditorSettingsActive.Value = _editorSettingsView.IsVisible;

            UpdateLoopRange();
        }

        // ==================== Panels ====================

        public void SetLeftPanelOpen(bool open) => SetPanelOpen(_leftPanel, open);
        public void SetRightPanelOpen(bool open) => SetPanelOpen(_rightPanel, open);
        public void SetBottomPanelOpen(bool open) => SetPanelOpen(_bottomPanel, open);

        // ANIMATED, exactly like the handle's own click and unlike everything else here, for the
        // reason BindHandle states: this is one gesture aimed at one panel, and the animation is
        // what tells the author which of the three moved.

        /// <summary> Opens or closes one panel and hands it the keyboard - what a shortcut does. </summary>
        public void ToggleLeftPanel() => TogglePanel(_leftPanel, _leftContent);

        /// <inheritdoc cref="ToggleLeftPanel"/>
        public void ToggleRightPanel() => TogglePanel(_rightPanel, _rightTabView);

        /// <inheritdoc cref="ToggleLeftPanel"/>
        public void ToggleBottomPanel() => TogglePanel(_bottomPanel, _bottomTabView);

        // A SHORTCUT THAT OPENS A PANEL MUST ALSO HAND IT THE KEYBOARD, or the author reaches for
        // the pointer to do the very thing the shortcut existed to avoid: every navigable surface in
        // this editor takes focus on pointer-down and on nothing else (BaseTimelineView's
        // OnFocusForNavigation, FrameHierarchyView's own rows), so a panel opened from a key press
        // starts deaf to the arrows it was opened for.
        //
        // Closing takes focus BACK for the same reason it is given: UI Toolkit leaves the focused
        // element focused when it is displayed away, so the arrows would go on reaching a panel that
        // is no longer on screen.
        private void TogglePanel(Panel panel, TabView tabView) => TogglePanel(panel, tabView, null);

        /// <inheritdoc cref="ToggleLeftPanel"/>
        private void TogglePanel(Panel panel, VisualElement element) => TogglePanel(panel, null, element);

        private void TogglePanel(Panel panel, TabView tabView, VisualElement element)
        {
            var open = !panel.IsOpen;
            SetPanelOpen(panel, open, animated: true);

            ClearPendingFocus();

            if (open)
            {
                _pendingFocusPanel = panel;
                _pendingFocusTabView = tabView;
                _pendingFocusElement = element;
            }
            else if (panel.Element != null && UIFocusUtils.IsFocusInside(panel.Element))
            {
                (panel.Element.panel?.focusController?.focusedElement as VisualElement)?.Blur();
            }

            // Read off the three panels rather than off this press, exactly as ToggleMinimizeAllPanels
            // reads them: the toolbar button must offer "minimize" the moment anything is open again.
            PanelsMinimized.Value = !(_leftPanel.IsOpen || _rightPanel.IsOpen || _bottomPanel.IsOpen);
        }

        // WHAT IS FOCUSED IS THE ACTIVE TAB, not the panel and not "the first focusable descendant".
        // Every one of these views is registered ON its Tab element (EditorScope: "timeline-level-tab",
        // "inspector-tab", ...) - or, where a panel has no tabs, on the panel's own content root
        // ("frame-hierarchy-panel") - and registers its own key handler there, so focusing an ancestor
        // would put the event target somewhere that handler's propagation path never reaches. A Tab
        // also holds no text, so UIFocusUtils.IsEditingText stays false and every other polled
        // shortcut keeps firing - which the inspector's first focusable descendant, a text field,
        // would not have kept true.
        //
        // DEFERRED to a later tick rather than done in the toggle: an animated open leaves Percent at
        // zero for that frame, so the panel is still display:none, and Focus() on an undisplayed
        // element does nothing and reports nothing either.
        private void ApplyPendingFocus()
        {
            if (_pendingFocusPanel == null) return;

            // Closed again before the animation got anywhere - the author changed their mind, and
            // focusing what they just dismissed is worse than not focusing at all.
            if (!_pendingFocusPanel.IsOpen)
            {
                ClearPendingFocus();
                return;
            }

            // resolvedStyle rather than IsOpen: `display` is written FROM IsOpen but only resolves at
            // the next layout, and this is the one question Focus() answers silently.
            var element = _pendingFocusPanel.Element;
            if (element == null || element.resolvedStyle.display == DisplayStyle.None) return;

            // The tab is resolved HERE rather than at the toggle, because which one is active can
            // have changed in between; a panel with no tabs at all supplied its element outright.
            VisualElement target = _pendingFocusTabView?.activeTab;
            target ??= _pendingFocusElement;

            ClearPendingFocus();
            if (target == null) return;

            // Made focusable here rather than in the UXML: which element a view listens on is decided
            // by EditorScope's registration, and a `focusable` attribute in the markup would be a
            // second place the same fact is written and could drift from it.
            target.focusable = true;
            target.Focus();
        }

        private void ClearPendingFocus()
        {
            _pendingFocusPanel = null;
            _pendingFocusTabView = null;
            _pendingFocusElement = null;
        }

        /// <summary> A panel's drag range, as the settings asset authors it. </summary>
        private PanelRange RangeOf(Panel panel) => panel.Edge switch
        {
            PanelEdge.Left => _editorSettings.Panels.Left,
            PanelEdge.Right => _editorSettings.Panels.Right,
            _ => _editorSettings.Panels.Bottom
        };

        private void SetPanelOpen(Panel panel, bool open, bool animated = false)
        {
            panel.State.SetOpen(open, RangeOf(panel), animated);
            UpdatePanelSizes();
        }

        private void AnimatePanels(float deltaSeconds)
        {
            var moved = _leftPanel.State.Step(deltaSeconds);
            moved |= _rightPanel.State.Step(deltaSeconds);
            moved |= _bottomPanel.State.Step(deltaSeconds);
            if (moved) UpdatePanelSizes();
        }

        // ==================== Swipe ====================

        // Every transition lives on PanelSwipeState; what is left here is the wiring plus the one
        // thing that state cannot answer - what a pixel of travel is worth on this screen.

        private static void BeginDrag(Panel panel)
        {
            panel.State.Press();
        }

        private void Drag(Panel panel, float travelPixels)
        {
            panel.State.Drag(travelPixels, FramePixels(panel.Edge), panel.Edge, RangeOf(panel));
            UpdatePanelSizes();
        }

        private void EndDrag(Panel panel)
        {
            panel.State.Release(RangeOf(panel));
            UpdatePanelSizes();
        }

        // What one pixel of travel is worth, per edge. The horizontal panels are exactly their
        // percent of the frame's width (PanelLayoutMath's left-panel rescale cancels out, and it
        // clamps only once left + right pass 100, which the authored maxima cannot reach). The
        // bottom one is not: the fixed timeline strip comes off the height before either vertical
        // share resolves, so a percent of the WHOLE height would make the panel lag the finger by
        // the strip's share of the drag.
        private float FramePixels(PanelEdge edge)
        {
            if (_container == null) return 0f;
            if (edge != PanelEdge.Bottom) return _container.resolvedStyle.width;

            var strip = _timelinePanel?.resolvedStyle.height ?? 0f;
            if (float.IsNaN(strip)) strip = 0f;
            return _container.resolvedStyle.height - strip;
        }

        // ==================== Minimize all ====================

        // Which way the button goes is read off the PANELS, not off the flag: the editor opens with
        // all three closed, so a flag starting at "not minimized" spent the first press minimizing
        // what was already minimized - visibly nothing, and only the second press did anything. The
        // same mismatch appears whenever the author closes the last panel by hand.
        public void ToggleMinimizeAllPanels()
        {
            var anyOpen = _leftPanel.IsOpen || _rightPanel.IsOpen || _bottomPanel.IsOpen;
            if (anyOpen) MinimizeAllPanels();
            else RestoreAllPanels();
        }

        private void MinimizeAllPanels()
        {
            _savedLeftOpen = _leftPanel.IsOpen;
            _savedRightOpen = _rightPanel.IsOpen;
            _savedBottomOpen = _bottomPanel.IsOpen;

            SetLeftPanelOpen(false);
            SetRightPanelOpen(false);
            SetBottomPanelOpen(false);

            PanelsMinimized.Value = true;
        }

        private void RestoreAllPanels()
        {
            var noneWereOpen = !_savedLeftOpen && !_savedRightOpen && !_savedBottomOpen;

            SetLeftPanelOpen(noneWereOpen || _savedLeftOpen);
            SetRightPanelOpen(noneWereOpen || _savedRightOpen);
            SetBottomPanelOpen(noneWereOpen || _savedBottomOpen);

            PanelsMinimized.Value = false;
        }

        // ==================== Tabs ====================

        public void SetRightPanelTab(RightPanelTab tab)
        {
            _rightTabRequest.Request((int)tab);
            SetTab(_rightTabView, _rightPanel, (int)tab);
        }

        public void SetBottomPanelTab(BottomPanelTab tab) => SetTab(_bottomTabView, _bottomPanel, (int)tab);

        private void SetTab(TabView tabView, Panel panel, int index)
        {
            tabView.selectedTabIndex = index;
            if (panel.IsOpen) return;
            SetPanelOpen(panel, true);
        }

        // A tab whose content is a placeholder is worse than no tab: it costs a click to find out
        // there is nothing there, and every one of the five can be empty at once. So the header goes
        // away with the content, and a panel with nothing to inspect says so once instead of five
        // times. Polled with the rest of this service's state - the placeholders are written by five
        // independent views and none of them announces it.
        private void UpdateRightTabAvailability()
        {
            var headers = GetRightTabHeaders();
            if (headers == null) return;

            for (var i = 0; i < headers.Length; i++)
            {
                _rightTabAvailable[i] = IsTabAvailable(_rightTabPlaceholders[i]);
                headers[i].style.display = _rightTabAvailable[i] ? DisplayStyle.Flex : DisplayStyle.None;
            }

            var request = _rightTabRequest.Poll(_rightTabAvailable, out var requested);
            if (request == PanelTabRequestState.Apply)
                _rightTabView.selectedTabIndex = requested;

            // The selected tab going unavailable is the ordinary case (deselecting an object), not an
            // edge one - land on the first tab that has something rather than on a hidden header.
            var target = PanelTabMath.ResolveSelection(_rightTabAvailable, _rightTabView.selectedTabIndex);
            var anyAvailable = target >= 0;

            _rightTabView.style.display = anyAvailable ? DisplayStyle.Flex : DisplayStyle.None;
            if (_rightPanelPlaceholder != null)
                _rightPanelPlaceholder.style.display = anyAvailable ? DisplayStyle.None : DisplayStyle.Flex;

            if (request != PanelTabRequestState.Hold
                && anyAvailable && target != _rightTabView.selectedTabIndex)
                _rightTabView.selectedTabIndex = target;
        }

        // The INLINE display, not the resolved one: an unselected tab is itself display:none, and UI
        // Toolkit stops resolving a hidden subtree, so its placeholder's resolvedStyle is whatever it
        // was when the tab was last visible. Every placeholder carries an inline value from the
        // moment the UXML loads, so there is nothing to fall back to.
        private static bool IsTabAvailable(VisualElement placeholder)
            => placeholder == null || placeholder.style.display.value == DisplayStyle.None;

        private VisualElement[] GetRightTabHeaders()
        {
            if (_rightTabHeaders != null)
                return _rightTabHeaders.Length > 0 ? _rightTabHeaders : null;

            var headers = _rightTabView.Query<VisualElement>(className: TabHeaderClass).ToList();
            if (headers.Count != _rightTabPlaceholders.Length)
            {
                // Retried rather than given up on until the TabView is on a panel: a tree that has
                // not been attached yet is not the same answer as a class that no longer exists.
                if (_rightTabView.panel == null) return null;

                BHLogger.LogWarning<EditorPanelsService>($"Right panel tab headers not resolved " +
                                                         $"(found {headers.Count}, expected {_rightTabPlaceholders.Length}) - " +
                                                         $"every tab stays visible");
                _rightTabHeaders = Array.Empty<VisualElement>();
                return null;
            }

            _rightTabHeaders = headers.ToArray();
            return _rightTabHeaders;
        }

        // Shares go to flex-grow, never to width/height - see Utils/PanelLayoutMath's own note for
        // why a percentage cannot be used at this nesting depth.
        private void UpdatePanelSizes()
        {
            var layout = PanelLayoutMath.Resolve(_leftPanel.Percent, _rightPanel.Percent, _bottomPanel.Percent);

            if (_leftPanel.Element != null) _leftPanel.Element.style.flexGrow = layout.LeftWidth;
            if (_rightPanel.Element != null) _rightPanel.Element.style.flexGrow = layout.RightWidth;
            if (_bottomPanel.Element != null) _bottomPanel.Element.style.flexGrow = layout.BottomHeight;

            _mainPanel.style.flexGrow = layout.MainWidth;
            _topPanel.style.flexGrow = layout.TopHeight;
            _containerPanel.style.flexGrow = layout.ContainerWidth;

            // The left handle is the only one whose position has to be WRITTEN. The other two sit
            // on a box boundary that layout already moves for them - the right handle at the right
            // edge of top-panel, which is where the right panel begins, and the bottom one inside
            // the timeline strip, which rides on top of the bottom panel. The left panel's edge is
            // interior to top-panel, so it takes the share PanelLayoutMath just resolved.
            if (_leftPanel.Handle != null)
            {
                _leftPanel.Handle.style.left = Length.Percent(layout.LeftWidth);

                // ...and it is the only one that then needs a gap written for it too. The right
                // handle rides main-panel's own edge, so the right panel's 4px margin is what
                // separates the two; the left handle is written to a boundary INTERIOR to
                // top-panel, and the left panel's margin lies on the far side of it, so nothing
                // separates the handle from the panel it belongs to and the two read as fused.
                // Only while the panel is OPEN: closed, the handle rides the screen edge and an
                // inset there would be a gap against nothing.
                _leftPanel.Handle.EnableInClassList(HandleInsetClass, layout.LeftWidth > 0f);
            }

            _leftPanel.ApplyChrome(_editorSettings.Panels.Left);
            _rightPanel.ApplyChrome(_editorSettings.Panels.Right);
            _bottomPanel.ApplyChrome(_editorSettings.Panels.Bottom);
        }

        // ==================== Loop range ====================

        // Writes into PlayData, read back by PlayerService.ApplyLoop() (BH.Services.Root, a lower
        // layer that can't depend on GameEditor types directly - PlayData is the shared handoff
        // point both layers already touch). Local loop only engages with exactly one object OR
        // exactly one audio track selected (an unambiguous "the thing the author is looking at on
        // the Local timeline" - see LocalTimelineView's own IFrameBounds-based binding); any other
        // selection count/combination falls back to the whole-level Global range.
        private void UpdateLoopRange()
        {
            if (_gameData.Level == null)
            {
                _playData.loopRangeActive = false;
                return;
            }

            if (IsLocalTimelineActive && TryGetSingleSelectedLoop(out var span))
            {
                _playData.loopRangeActive = true;
                _playData.loopWraps = _gameData.Settings.GameEditor.Timeline.LocalLoop;
                _playData.loopStartFrame = span.StartFrame;
                _playData.loopEndFrame = span.EndFrame;
                return;
            }

            _playData.loopRangeActive = true;
            _playData.loopWraps = _gameData.Settings.GameEditor.Timeline.GlobalLoop;
            _playData.loopStartFrame = FrameRules.MinFrame;
            _playData.loopEndFrame = FrameRules.EndBoundaryOf(_gameData.Level.Settings.FrameDuration);
        }

        // THE SPAN AUTOPLAY LOOPS OVER IS THE RESOLVED ONE, NOT THE AUTHORED ONE, and reading
        // the authored one here is what made a local loop disagree with the ruler drawn above
        // it. An ANCHORED edge follows the parent's, so a child of a lengthened prefab plays
        // past the number stored on it (the last 60 frames simply never ran, the loop snapping
        // back at the authored end) and a child of a parent SHRUNK under it plays less than the
        // number stored on it. FrameSpanContextService.GetShownSpan is the one place "what span
        // is this drawn at" is answered, and LocalTimelineView.ShownSpan already asks it - so
        // the ruler, the scrub and the loop now come out of one derivation instead of two.
        //
        // An audio track keeps its own span: it has no parent object to resolve an anchor
        // against, and GetShownSpan takes a RectObject for exactly that reason.
        private bool TryGetSingleSelectedLoop(out FrameSpan span)
        {
            if (TryGetSingleSelectedObject(out var obj))
            {
                span = _spanContext.GetShownSpan(obj);
                return true;
            }

            if (TryGetSingleSelectedAudioTrack(out var track))
            {
                span = track.Span;
                return true;
            }

            span = default;
            return false;
        }

        private bool TryGetSingleSelectedObject(out RectObject obj)
        {
            obj = null;
            if (_objectSelection.SelectedCount != 1) return false;

            using var ids = _objectSelection.SelectedIds.ToNativeArray(Allocator.Temp);
            // ActiveObjectScope, not the hardcoded level - while Prefab Mode is active, the
            // selected id is one of the TEMPLATE's own inner ids (see ObjectId's own doc comment:
            // ids are only unique within their own scope), which can numerically coincide with an
            // unrelated Level.Game object's id. TryGetObject rather than Objects[..], since a
            // template's root is a FIELD and answers to no dictionary lookup (see Prefab.Root) -
            // with the plain lookup, selecting the root left autoplay looping over the whole level.
            return _gameData.ActiveObjectScope.TryGetObject(ids[0], out obj);
        }

        private bool TryGetSingleSelectedAudioTrack(out LevelTrack track)
        {
            track = null;
            if (_audioSelection.SelectedCount != 1) return false;

            AudioId audioId = default;
            foreach (var id in _audioSelection.SelectedIds)
            {
                audioId = id;
                break;
            }

            return _gameData.Level.Audio.Tracks.TryGetValue(audioId, out track);
        }

        // ONE handle per panel, and it is the panel's whole chrome. The two buttons it replaced - a
        // floating arrow while closed, an X inside the panel while open - were swapped by `display`,
        // which is exactly what made a swipe impossible: the element a gesture holds on to may not
        // stop existing halfway through it. This one is always present, rides the panel's own edge
        // and says how open the panel is by how far its arrow has turned.
        //
        // A CLASS rather than a struct, because a panel is now a small state machine (a current
        // width, a width it is travelling to, a width it remembers, a drag in progress) that four
        // callbacks mutate from outside. Every call site used to pass it by `ref` for the same
        // reason, and one that forgot would have written into a copy.
        private sealed class Panel : IDisposable
        {
            [CanBeNull] public readonly VisualElement Element;
            [CanBeNull] public readonly Button Handle;
            public readonly PanelEdge Edge;

            /// <summary> The width and the gesture acting on it - every transition lives there. </summary>
            public PanelSwipeState State;

            [CanBeNull] public PanelSwipeHandle Gesture;

            public float Percent => State.Percent;
            public bool IsOpen => State.IsOpen;

            public Panel(VisualElement root, string panelName, string handleName, PanelEdge edge)
            {
                Element = root.Q<VisualElement>(panelName);
                Handle = root.Q<Button>(handleName);
                Edge = edge;
            }

            /// <summary> Hides a panel at zero width, and turns the handle's arrow to match. </summary>
            public void ApplyChrome(PanelRange range)
            {
                // A zero-width panel is DISPLAYED AWAY rather than left at flex-grow 0, which is
                // what keeps every "am I visible" poll in this screen answering as it did: a
                // collapsed flex child is still laid out, and half the editor's per-frame work is
                // skipped by asking whether an ancestor is displayed.
                if (Element != null)
                    Element.style.display = IsOpen ? DisplayStyle.Flex : DisplayStyle.None;

                if (Handle != null)
                    Handle.style.rotate = new Rotate(Angle.Degrees(PanelSwipeMath.Rotation(Percent, range.Min)));
            }

            public void Close()
            {
                State.Reset();
                ApplyChrome(default);
            }

            public void Dispose() => Gesture?.Dispose();
        }
    }
}