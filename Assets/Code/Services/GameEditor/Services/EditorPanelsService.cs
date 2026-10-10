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
    // The left panel has no tabs: the hierarchy is the panel (a one-tab TabView cost a permanent header
    // band).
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
    /// Single source of truth for the editor's panel state: open panels, each TabView's tab, the settings
    /// screens. Polled once a frame (ITickable); ReactiveProperty emits only on change.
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

        // A right-panel tab is available exactly when its own placeholder is hidden: ONE condition per tab,
        // owned by its view. Index-aligned with RightPanelTab, which is also the TabView's own index space.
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

        // What was already known selected, so only a genuinely new selection switches tabs. The
        // after-every-edit replay no longer arrives on OnAdd (SelectionService.OnReaffirm carries
        // it), so this now only filters an id added again while still selected.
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

        // "Minimize all": the first press snapshots which panels are open and closes all; the second restores
        // that, or opens all 3 if none were open (restoring nothing would be a no-op).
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

        // A click toggles WITH the animation, everything else opens instantly: a panel opened by a selection
        // has no gesture to narrate.
        private void BindHandle(Panel panel)
        {
            if (panel.Handle == null) return;

            // The Button's own manipulator is REMOVED: Clickable captures the pointer itself, so the handle's
            // second capture made UI Toolkit announce a PointerCaptureOutEvent that ended every swipe
            // (Docs/Editor/PANELS.md).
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
                return; // already known - not a new selection
            SelectRightPanelTab(RightPanelTab.Object);
        }

        // The three selection subscriptions go through this and nothing else: a selection may always CHOOSE
        // the tab but opens a closed panel only while SelectionAutoOpenActive. Every other SetRightPanelTab
        // caller is a gesture aimed AT the panel.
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

        // A shortcut that opens a panel must also hand it the keyboard: navigable surfaces take focus on
        // pointer-down only. Closing takes focus BACK: UI Toolkit leaves a display-none element focused, so
        // arrows would reach a closed panel.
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

        // Focus the active TAB: views register their key handler on the Tab (or the panel content root), and
        // a Tab holds no text, so IsEditingText stays false. DEFERRED a tick: Focus() on a display:none
        // element does nothing, silently.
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

        // What one pixel of travel is worth, per edge. The bottom panel is not its percent of the height: the
        // fixed timeline strip comes off the height before either vertical share resolves.
        private float FramePixels(PanelEdge edge)
        {
            if (_container == null) return 0f;
            if (edge != PanelEdge.Bottom) return _container.resolvedStyle.width;

            var strip = _timelinePanel?.resolvedStyle.height ?? 0f;
            if (float.IsNaN(strip)) strip = 0f;
            return _container.resolvedStyle.height - strip;
        }

        // ==================== Minimize all ====================

        // Direction is read off the PANELS, not the flag: the editor opens with all three closed, so a flag
        // starting at "not minimized" wasted the first press.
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

        // A tab holding only a placeholder costs a click to find out, so its header goes away with the
        // content. Polled: five independent views write the placeholders and none announces it.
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

        // The INLINE display, not the resolved one: UI Toolkit stops resolving a hidden subtree, so
        // resolvedStyle goes stale.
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

            // Only the left handle's position is WRITTEN: the other two sit on a box boundary that layout
            // already moves. The left panel's edge is interior to top-panel, so it takes the share
            // PanelLayoutMath just resolved.
            if (_leftPanel.Handle != null)
            {
                _leftPanel.Handle.style.left = Length.Percent(layout.LeftWidth);

                // It alone needs a gap written, and only while the panel is OPEN: nothing else separates it
                // from its panel, and closed, the handle rides the screen edge, where an inset would be a gap
                // against nothing.
                _leftPanel.Handle.EnableInClassList(HandleInsetClass, layout.LeftWidth > 0f);
            }

            _leftPanel.ApplyChrome(_editorSettings.Panels.Left);
            _rightPanel.ApplyChrome(_editorSettings.Panels.Right);
            _bottomPanel.ApplyChrome(_editorSettings.Panels.Bottom);
        }

        // ==================== Loop range ====================

        // Writes into PlayData, read back by PlayerService.ApplyLoop() (a lower layer that cannot see
        // GameEditor types). The local loop engages with exactly one object OR one audio track selected;
        // anything else loops the whole level.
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

        // The loop runs over the RESOLVED span (FrameSpanContextService.GetShownSpan), like the ruler: the
        // authored one disagrees for an anchored child. An audio track keeps its own span: no parent object
        // to resolve an anchor against.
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
            // ActiveObjectScope, not the level: in Prefab Mode the id is the TEMPLATE's own and may coincide
            // with a Level.Game id. TryGetObject, not Objects[..]: a template's root is a FIELD (see
            // Prefab.Root).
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

        // ONE handle per panel is its whole chrome, always present: a gesture's element may not vanish
        // halfway through it. A CLASS, not a struct: four callbacks mutate the state machine from outside (a
        // copy would swallow a write).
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
                // A zero-width panel is DISPLAYED AWAY, not left at flex-grow 0: a collapsed flex child is
                // still laid out.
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