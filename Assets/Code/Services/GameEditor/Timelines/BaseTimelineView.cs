using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.GameEditor;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Profiling;
using BH.Shared.Utils;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.Elements;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Timelines
{
    public abstract class BaseTimelineView : View
    {
        private readonly ScrollView _view;
        private readonly ScrollView _viewHorizontal;
        private readonly ScrollView _viewVertical;

        private readonly VisualElement _container;
        private readonly VisualElement _containerHorizontal;
        private readonly VisualElement _containerVertical;

        private readonly Button _reset;
        private IVisualElementScheduledItem _focusMarkerFollow;

        /// <summary> The tab's own "+" ("timeline-add"), or null on a tab that authors none - see
        /// OnAddClicked. </summary>
        private readonly Button _add;

        private readonly Button _toolSelection;
        private readonly Button _toolEdges;
        private readonly Button _toolScissors;
        private readonly Button _toolMarquee;
        private readonly Button _toolSnap;
        private readonly Button _toolBeatSnap;

        // The frame readout doubles as the "go to the playhead" control: a number needs no icon to say so.
        private readonly VisualElement _timeArea;
        private readonly Label _timeLabel;
        private int _shownTimeLabelFrame;
        private bool _timeLabelWritten;

        /// <summary> The per-tab button row ("timeline-buttons"). It is a SIBLING of the timeline
        /// body, not a child, so a view swapping its body for a placeholder has to hide this too -
        /// see SetChromeVisible. </summary>
        protected readonly VisualElement Toolbar;

        private readonly Button _toolExpansionCycle;

        // The hold that opens the mask window. LongPressGesture does NOT consume the press, so
        // the click it is followed by is still coming and would cycle the mode on top of opening
        // the window - the flag is what swallows it, the same shape LevelBrowserView takes.
        private LongPressGesture _cycleLongPress;
        private bool _cycleLongPressFired;

        private readonly KeybindingsService _keybindings;
        private readonly TimelineToolModeService _toolMode;

        /// <summary> Only for the arrow keys' ownership question - the preview avatar steers with
        /// them too (see EditorInputRoles.ResolveTimelineNavigation). Nothing else here reads it. </summary>
        private readonly EditorAvatarService _avatar;

        private readonly float _snapThresholdPx;
        private readonly List<int> _snapCandidates = new(64);
        public readonly Config ConfigData;

        private TimelineSegmentTree _timelineTree;

        // Reused rather than allocated per rebuild: on the level timeline this holds one entry per
        // object in the level, and a rebuild runs after every applied operation.
        private readonly List<TimelineItem> _rebuildBuffer = new();
        public readonly CompositeDisposable Disposables;

        /// <summary> The editor's shared context menu - this timeline fills it, it doesn't own it. </summary>
        protected readonly ContextMenuView ContextMenu;

        private readonly float _secondaryPressMoveThreshold;

        protected BaseTimelineView(KeybindingsService keybindings, TimelineToolModeService toolMode,
            ContextMenuView contextMenu, EditorAvatarService avatar, Config configData,
            EditorSettings.TimelineGroup timelineSettings,
            float snapThresholdPx, float secondaryPressMoveThreshold, VisualElement root) : base(root)
        {
            _timelineSettings = timelineSettings;
            _keybindings = keybindings;
            _toolMode = toolMode;
            _avatar = avatar;
            _snapThresholdPx = snapThresholdPx;
            _secondaryPressMoveThreshold = secondaryPressMoveThreshold;
            ContextMenu = contextMenu;
            ConfigData = configData;
            _scale = configData.defaultScale;
            _requestedScale = configData.defaultScale;

            _view = Root.Q<ScrollView>("timeline-view");
            _viewHorizontal = Root.Q<ScrollView>("timeline-horizontal-view");
            _viewVertical = Root.Q<ScrollView>("timeline-vertical-view");
            Toolbar = Root.Q<VisualElement>("timeline-buttons");

            _container = _view.Q<VisualElement>("timeline-container");
            _containerHorizontal = _viewHorizontal.Q<VisualElement>("timeline-horizontal-container");
            _containerVertical = _viewVertical.Q<VisualElement>("timeline-vertical-container");

            _reset = Toolbar.Q<Button>("timeline-reset");

            // Authored only by the tabs that have something to create (Level/Audio/Prefab) - the
            // same "which buttons a tab carries is authored in UXML" arrangement the tool buttons
            // below describe, and null-checked for the same reason.
            _add = Toolbar.Q<Button>("timeline-add");

            // Which buttons a tab carries is authored in UXML (absent ENTIRELY when unsupported, see
            // Timelines/CLAUDE.md), so every lookup below is null-checked.
            _toolSelection = Toolbar.Q<Button>("timeline-tool-selection");
            _toolEdges = Toolbar.Q<Button>("timeline-tool-edges");
            _toolScissors = Toolbar.Q<Button>("timeline-tool-scissors");
            _toolMarquee = Toolbar.Q<Button>("timeline-tool-marquee");
            _toolSnap = Toolbar.Q<Button>("timeline-snap");
            _toolBeatSnap = Toolbar.Q<Button>("timeline-beat-snap");
            // Authored only by the two tabs that draw OBJECTS, for the reason the tool buttons
            // above are: a timeline whose rows are keyframe tracks or audio layers has no tree
            // to fold, and a button that cannot do anything costs a slot and a legend.
            _toolExpansionCycle = Toolbar.Q<Button>("timeline-expansion-cycle");

            _timeArea = Root.Q<VisualElement>("timeline-time");
            _timeLabel = Root.Q<Label>("timeline-time-label");

            // Lane range defaults to ConfigData's [defaultMinLane, defaultMaxLane) until
            // SetLaneRange() is called with real data-derived bounds.
            MinLane = configData.defaultMinLane;
            MaxLane = configData.defaultMaxLane;

            _timelineTree = new TimelineSegmentTree(Allocator.Persistent);
            Disposables = new CompositeDisposable(32);
        }

        protected override void InitializeImpl()
        {
            // WheelScrollScale multiplies the engine's notch (Timelines/CLAUDE.md). Set here, not in the
            // constructor: it is virtual, and a base constructor runs before subclass fields are assigned.
            _view.mouseWheelScrollSize *= WheelScrollScale;

            // Pinch is TrickleDown: a clip's drag StopPropagations pointer-down, so a bubble handler never
            // saw a finger resting on a clip. Panning stays on bubble, where that StopPropagation protects
            // it.
            _view.SubscribeCallback<PointerDownEvent>(TrackPinchDown, TrickleDown.TrickleDown).AddTo(Disposables);
            _view.SubscribeCallback<PointerMoveEvent>(TrackPinchMove, TrickleDown.TrickleDown).AddTo(Disposables);
            _view.SubscribeCallback<PointerUpEvent>(TrackPinchUp, TrickleDown.TrickleDown).AddTo(Disposables);
            _view.SubscribeCallback<PointerCaptureOutEvent>(TrackPinchCaptureOut).AddTo(Disposables);

            _view.SubscribeCallback<PointerDownEvent>(View_OnDownEvent).AddTo(Disposables);
            _view.SubscribeCallback<PointerMoveEvent>(View_OnMoveEvent).AddTo(Disposables);
            _view.SubscribeCallback<PointerUpEvent>(View_OnUpEvent).AddTo(Disposables);

            _viewHorizontal.SubscribeCallback<PointerDownEvent>(ViewHorizontal_OnDownEvent).AddTo(Disposables);
            _viewHorizontal.SubscribeCallback<PointerMoveEvent>(ViewHorizontal_OnMoveEvent).AddTo(Disposables);
            _viewHorizontal.SubscribeCallback<PointerUpEvent>(ViewHorizontal_OnUpEvent).AddTo(Disposables);
            _viewHorizontal.SubscribeCallback<PointerCaptureOutEvent>(e => EndHorizontalScrub(e.pointerId))
                .AddTo(Disposables);

            _viewVertical.SubscribeCallback<PointerDownEvent>(ViewVertical_OnDownEvent).AddTo(Disposables);
            _viewVertical.SubscribeCallback<PointerMoveEvent>(ViewVertical_OnMoveEvent).AddTo(Disposables);
            _viewVertical.SubscribeCallback<PointerUpEvent>(ViewVertical_OnUpEvent).AddTo(Disposables);

            _view.horizontalScroller.SubscribeValueChanged(View_OnScrollerHorizontal).AddTo(Disposables);
            _view.verticalScroller.SubscribeValueChanged(View_OnScrollerVertical).AddTo(Disposables);
            _viewHorizontal.horizontalScroller.SubscribeValueChanged(ViewHorizontal_OnScrollerHorizontal)
                .AddTo(Disposables);
            _viewVertical.verticalScroller.SubscribeValueChanged(ViewVertical_OnScrollerVertical).AddTo(Disposables);

            // TrickleDown is load-bearing: ScrollView's own wheel handler sits on its contentViewport (a
            // descendant), so on bubble the built-in scroll has already run and StopPropagation is too late.
            _view.SubscribeCallback<WheelEvent>(View_OnWheelEvent, TrickleDown.TrickleDown).AddTo(Disposables);
            _viewHorizontal.SubscribeCallback<WheelEvent>(ViewHorizontal_OnWheelEvent, TrickleDown.TrickleDown)
                .AddTo(Disposables);
            _viewVertical.SubscribeCallback<WheelEvent>(ViewVertical_OnWheelEvent, TrickleDown.TrickleDown)
                .AddTo(Disposables);

            _view.contentViewport.SubscribeCallback<GeometryChangedEvent>(OnViewportGeometryChanged).AddTo(Disposables);

            // The readout is a plain Label (no Clickable, no ClickEvent): the tap is resolved from the
            // pointer pair, captured so the up half arrives even when the finger drifts off the box
            // mid-hold.
            if (_timeArea != null)
            {
                _timeArea.SubscribeCallback<PointerDownEvent>(OnTimeAreaPointerDown).AddTo(Disposables);
                _timeArea.SubscribeCallback<PointerUpEvent>(OnTimeAreaPointerUp).AddTo(Disposables);
                _timeArea.SubscribeCallback<PointerCaptureOutEvent>(OnTimeAreaCaptureOut).AddTo(Disposables);
            }

            _reset.SubscribeCallback<ClickEvent>(OnReset).AddTo(Disposables);
            if (_add != null)
                _add.SubscribeCallback<ClickEvent>(OnAdd).AddTo(Disposables);

            SetupToolButtons();
            RegisterKeyboardNavigation();

            _onClicked.AddTo(Disposables);
            _horizontalAreaScrubbed.AddTo(Disposables);
            _horizontalAreaScrubEnded.AddTo(Disposables);

            InitializeContextMenu();
            StartVisibilityPoll();

            base.InitializeImpl();
            return;

            void OnReset(ClickEvent _) => OnResetClicked();
            void OnAdd(ClickEvent _) => OnAddClicked();

            void OnTimeAreaPointerDown(PointerDownEvent e)
            {
                _timeArea.CapturePointer(e.pointerId);
                StartFocusMarkerFollow();
                e.StopPropagation();
            }

            void OnTimeAreaPointerUp(PointerUpEvent e)
            {
                if (_timeArea.HasPointerCapture(e.pointerId)) _timeArea.ReleasePointer(e.pointerId);
                StopFocusMarkerFollow();
                // A short press ends before the hold delay elapses and centres once; a long one has
                // already been following, and centring again costs nothing.
                OnFocusMarkerClicked();
            }

            void OnTimeAreaCaptureOut(PointerCaptureOutEvent _) => StopFocusMarkerFollow();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            StopFocusMarkerFollow();
            StopVisibilityPoll();

            for (var i = 0; i < _drawers.Count; i++)
                _drawers[i].Dispose();
            _drawers.Clear();

            _timelineTree.Dispose();
            if (_marqueeQueryResults.IsCreated) _marqueeQueryResults.Dispose();
            Disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            OnFocusMarkerClicked();
        }

        #region PointerEvents

        // Пинч отслеживается независимо от однопальцевого драга (в фазе TrickleDown, см. подписки):
        // второй одновременный указатель переводит жест в режим зума и отменяет обычный пан.
        private void View_OnDownEvent(PointerDownEvent e)
        {
            if (_pinchPointers.Count >= 2) return; // палец #2 - это уже пинч, обычный драг не начинаем
            OnDown(e, TimelineArea.Main);
        }

        private void View_OnMoveEvent(PointerMoveEvent e)
        {
            if (_pinchPointers.Count >= 2) return; // пинч владеет жестом - подавляем пан на это движение
            OnMove(e, TimelineArea.Main);
        }

        private void View_OnUpEvent(PointerUpEvent e) => OnUp(e, TimelineArea.Main);

        private void ViewHorizontal_OnDownEvent(PointerDownEvent e) => OnDown(e, TimelineArea.Horizontal);
        private void ViewHorizontal_OnMoveEvent(PointerMoveEvent e) => OnMove(e, TimelineArea.Horizontal);
        private void ViewHorizontal_OnUpEvent(PointerUpEvent e) => OnUp(e, TimelineArea.Horizontal);

        private void ViewVertical_OnDownEvent(PointerDownEvent e) => OnDown(e, TimelineArea.Vertical);
        private void ViewVertical_OnMoveEvent(PointerMoveEvent e) => OnMove(e, TimelineArea.Vertical);
        private void ViewVertical_OnUpEvent(PointerUpEvent e) => OnUp(e, TimelineArea.Vertical);

        public enum TimelineArea : byte
        {
            None = 0,
            Main = 1,
            Horizontal = 2,
            Vertical = 3,
        }

        /// <summary> A resolved click (down and up in one place, no drag) in one of the three scroll areas.
        /// ContentPosition is in CONTENT pixels, the space TimelineDrawContext.ViewportPosition uses.
        /// </summary>
        public readonly struct TimelineClickEvent
        {
            public readonly float2 ContentPosition;
            public readonly TimelineArea Area;

            public TimelineClickEvent(float2 contentPosition, TimelineArea area)
            {
                ContentPosition = contentPosition;
                Area = area;
            }
        }

        // A gesture belongs to ONE pointer: a second finger's release used to end the first one's gesture
        // and raise a scrub-click the author never made (the ruler tracks no pinch).
        private TimelineArea _activeArea = TimelineArea.None;
        private int _activePointerId = -1;

        /// <summary>A second pointer joined this gesture at some point, so it was a pinch and its
        /// release selects nothing - true even after that second pointer has already left.</summary>
        private bool _gesturePinched;

        private float2 _startPosition;
        private float2 _startScrollerValues;

        // The marquee is LATCHED AT POINTER-DOWN, the same way the items drawer latches its own
        // _dragMode: a tool shortcut pressed mid-drag must not turn a pan into a box halfway
        // through, or the other way round.
        private bool _marqueeActive;
        private bool _marqueeHasRect;

        private readonly EditorSettings.TimelineGroup _timelineSettings;

        /// <summary> Where the pointer last was, in the area it pressed in - what the box is
        /// recomputed from while an autoscroll moves the content under it. </summary>
        private TimelineArea _marqueeArea;

        private float2 _marqueeLocal;

        private float2 _marqueeStartContent;
        private TimelineMarqueeMath.MarqueeRect _marqueeRect;

        private void OnDown(PointerDownEvent e, TimelineArea area)
        {
            if (e.button != 0)
                return; // left button only - right button is the context menu, see ContextClickEvent handling below
            if (_activeArea != TimelineArea.None) return;
            _activeArea = area;
            _activePointerId = e.pointerId;
            _gesturePinched = false;

            _startPosition = e.localPosition.ToFloat2();
            _startScrollerValues = new float2(_view.horizontalScroller.value, _view.verticalScroller.value);

            // The scroller values are recorded either way: a press with the Marquee tool on can
            // still turn out to be a pan (the middle button), and two floats cost nothing.
            _marqueeActive = _marqueeDrawer != null && area == TimelineArea.Main
                                                    && EditorInputRoles.ResolveTimelineDrag(e.pointerType, e.button,
                                                        MarqueeToolActive,
                                                        isMainArea: true) == TimelineDragRole.Marquee;
            _marqueeHasRect = false;
            if (_marqueeActive)
            {
                // The autoscroll below starts ticking IMMEDIATELY, i.e. possibly before the first
                // move, so the pointer state it recomputes the box from is seeded here rather than
                // in OnMove - an unseeded _marqueeArea is None and None is not a content space.
                _marqueeArea = area;
                _marqueeLocal = _startPosition;
                _marqueeStartContent = ContentPositionOf(area, _startPosition);

                // NO DELAY FOR A BOX, unlike a clip drag: a box is a preview of a selection
                // and costs nothing to redraw, so waiting before it follows the pointer would
                // only read as the box refusing to grow.
                BeginEdgeScroll(e.position, 0f, RefreshMarqueeAfterScroll);
            }

            ((VisualElement)e.currentTarget).CapturePointer(e.pointerId);

            if (area == TimelineArea.Horizontal)
            {
                _horizontalScrubPointerId = e.pointerId;
                RaiseHorizontalScrub(_startPosition);
            }
        }

        private void OnMove(PointerMoveEvent e, TimelineArea area)
        {
            if (_activeArea == TimelineArea.None || _activeArea != area) return;
            if (e.pointerId != _activePointerId) return;

            var position = e.localPosition.ToFloat2();

            if (area == TimelineArea.Horizontal)
            {
                RaiseHorizontalScrub(position);
                return;
            }

            // Above the pan math and below the ruler's scrub: the box replaces panning for this
            // gesture, and the ruler never had one to replace.
            if (_marqueeActive)
            {
                _marqueeArea = area;
                _marqueeLocal = position;
                UpdateEdgeScroll(e.position);
                UpdateMarquee(ContentPositionOf(area, position));
                return;
            }

            var diffPosition = position - _startPosition;
            var diffValues = _startScrollerValues - diffPosition;

            if (_activeArea != TimelineArea.Vertical) SetHorizontal(diffValues.x);
            if (_activeArea != TimelineArea.Horizontal) SetVertical(diffValues.y);
        }

        private void OnUp(PointerUpEvent e, TimelineArea area)
        {
            // релиз захвата - безусловно, независимо от того, актуален ли ещё _activeArea
            // (пинч мог его сбросить в None раньше, если второй палец лёг поверх первого драга)
            var target = (VisualElement)e.currentTarget;
            if (target.HasPointerCapture(e.pointerId))
                target.ReleasePointer(e.pointerId);

            if (area == TimelineArea.Horizontal) EndHorizontalScrub(e.pointerId);

            if (_activeArea != area || e.pointerId != _activePointerId) return;
            _activeArea = TimelineArea.None;
            _activePointerId = -1;

            // Unconditional: the gesture is over whichever way it ends, and a ticker left running
            // would go on scrolling the view under a pointer nobody is holding.
            EndEdgeScroll();

            // A pinch is never a click, and the finger left behind is the case this is for: it keeps
            // panning from where it stands once the other one leaves (see TrackPinchUp), so by its own
            // release it has "not moved" and every other test here reads it as an ordinary tap.
            var position = e.localPosition.ToFloat2();
            var click = !_gesturePinched && BHMath.Approximately(position, _startPosition);

            // A BOX THAT NEVER MOVED IS A CLICK, and that is what gives the tool its own clearing
            // gesture for free: a tap on empty space still reaches OnClicked, i.e. DeselectAll, and a
            // tap on a clip still selects it - the author keeps click-to-select under every tool.
            if (_marqueeActive)
            {
                _marqueeActive = false;
                _marqueeDrawer.Hide();

                if (!click && _marqueeHasRect)
                {
                    _marqueeHasRect = false;
                    _gesturePinched = false;
                    CommitMarquee(_marqueeRect);
                    return;
                }

                _marqueeHasRect = false;
            }

            _gesturePinched = false;
            if (click) RaiseClicked(area, position);
        }

        #endregion

        #region Context Menu (right-click)

        private readonly List<ContextMenuItem> _contextMenuItems = new(8);

        /// <summary> Content-pixel position (as TimelineClickEvent.ContentPosition, Main area) of the press
        /// that opened the current menu; views convert it via TimelineItemsDrawer.TryContentToFrameLane.
        /// </summary>
        protected float2 ContextMenuClickPosition => ContextMenu.Anchor.SurfacePosition;

        private void InitializeContextMenu()
        {
            // The menu itself is no longer built here: it is one shared view over the whole editor
            // screen (ContextMenuView), because a menu built inside this timeline was clipped by this
            // timeline's own panel and could never be reused by anything outside the bottom panel.
            Disposables.Add(new SecondaryPressGesture(_view, _secondaryPressMoveThreshold, OnSecondaryPress));
        }

        // Whether a press may open a menu at all is EditorInputRoles' call, never this view's - that
        // is what keeps a timeline from answering the same gesture differently from the viewport by
        // accident.
        private void OnSecondaryPress(PointerUpEvent e)
        {
            if (EditorInputRoles.ResolveSecondaryPress(EditorSurface.Timeline, e.pointerType,
                    e.button, avatarActive: false) != PressRole.ContextMenu) return;

            OpenContextMenu(e.localPosition.ToFloat2(), e.position);
        }

        // The menu belongs to EMPTY SPACE only: items are drag targets first (move, trim, slip, cut), and
        // whatever an item's menu would offer is reachable from the inspector, toolbar or a shortcut.

        /// <summary>
        /// Opens this timeline's empty-space menu for a press at <paramref name="viewLocalPosition"/>
        /// (local to the main scroll view) and <paramref name="panelPosition"/> (panel space).
        /// </summary>
        protected void OpenContextMenu(float2 viewLocalPosition, Vector2 panelPosition)
        {
            // Scroller offsets are read HERE, at the press, and stored in the anchor. Reading them
            // when an item is finally clicked would answer for wherever the timeline has scrolled to
            // in the meantime - see ContextMenuAnchor.
            var scrollerOffset = new float2(ToContentX(_view.horizontalScroller.value), _view.verticalScroller.value);
            var contentPosition = scrollerOffset + viewLocalPosition;

            if (IsOverItem(contentPosition)) return;

            _contextMenuItems.Clear();
            BuildContextMenu(_contextMenuItems);
            if (_contextMenuItems.Count == 0) return;

            ContextMenu.Open(new ContextMenuAnchor(panelPosition, contentPosition), _contextMenuItems);
        }

        /// <summary>
        /// Fills the menu for a press on empty space, once per opening - what a timeline offers
        /// depends on where the press landed and on what is selected. An empty list opens nothing.
        /// </summary>
        protected virtual void BuildContextMenu(List<ContextMenuItem> items)
        {
        }

        /// <summary> Whether a press at this content position landed on an item - answered by the
        /// concrete timeline, which owns the items drawer holding the spatial index. </summary>
        protected virtual bool IsOverItem(float2 contentPosition) => false;

        #endregion

        #region Add button ("+")

        // THE "+" IS THE TAB'S OWN: a right-click creates at the pressed position, but nothing on screen
        // says it offers anything. "+" has no position, so it creates at the playhead. UXML decides which
        // tabs have it.

        /// <summary> The tab's "+" was pressed. Default does nothing - the base class deliberately
        /// knows nothing about what any timeline creates. </summary>
        protected virtual void OnAddClicked()
        {
        }

        /// <summary>
        /// Opens <paramref name="items"/> as a dropdown under the "+" - for a tab that creates more
        /// than one kind of thing. A no-op without a "+" to hang it on.
        /// </summary>
        protected void OpenAddMenu(List<ContextMenuItem> items)
        {
            if (_add == null || items.Count == 0) return;

            // Anchored at the button's TOP edge, unlike EditorView.OnAddObject: this row is at the screen
            // bottom, the menu flips above the anchor, and flipping from the bottom edge would land it ON
            // the button.
            var bound = _add.worldBound;
            var anchor = new float2(bound.xMin, bound.yMin);
            ContextMenu.Open(new ContextMenuAnchor(anchor, anchor), items);
        }

        #endregion

        #region Pinch to zoom (mobile)

        private readonly Dictionary<int, float2> _pinchPointers = new(2);
        private readonly List<int> _pinchCaptureBuffer = new(2);
        private float _pinchStartDistance;
        private float _pinchStartScale;

        // SPLIT IN TWO SO THE BASE HALF CANNOT BE FORGOTTEN. Five timelines override the item half
        // and none of them calls base, which was harmless while the base did nothing - and would have
        // meant five places silently skipping the marquee's own cancellation the moment it did.

        /// <summary> Abandons everything this timeline had grabbed, because a second finger turned
        /// the gesture into a pinch and a pinch commits nothing. </summary>
        private void CancelPointerGestures()
        {
            CancelMarquee();
            CancelItemGestures();
        }

        /// <summary> Abandons whatever a finger had already grabbed on an ITEM - a clip drag, a trim,
        /// a pending cut. Overridden by every timeline owning an items drawer. </summary>
        protected virtual void CancelItemGestures()
        {
        }

        // Panel space, not e.localPosition: two fingers land on different content elements, so two
        // localPositions have two origins and their distance is meaningless.
        private void TrackPinchDown(PointerDownEvent e)
        {
            _pinchPointers[e.pointerId] = new float2(e.position.x, e.position.y);

            // A third finger zooms nothing, but it is captured all the same: an uncaptured entry that
            // never reports its release is what wedges this dictionary, and one wedged entry is enough
            // to suppress every later pan and tap.
            if (_pinchPointers.Count > 2)
            {
                CapturePinchPointers();
                e.StopPropagation();
                return;
            }

            if (_pinchPointers.Count != 2) return;

            // второй палец лёг на экран - прерываем обычный однопальцевый пан, если он уже шёл
            _activeArea = TimelineArea.None;
            _activePointerId = -1;
            _gesturePinched = true;

            // ...and cancel what a finger already grabbed INSIDE the view: a pinch commits nothing, and a
            // drag that never moved would read as a click (reselect, or CUT in Scissors mode).
            CancelPointerGestures();

            // Capture both fingers: an uncaptured one lifted outside sends its up elsewhere, this dictionary
            // keeps the entry forever, and every later single-finger pan and tap is suppressed.
            CapturePinchPointers();

            _pinchStartDistance = math.max(GetPinchDistance(), 1e-3f);
            _pinchStartScale = _scale;

            // The finger that starts a pinch must not also start a drag under it - this runs in
            // TrickleDown, so stopping here is what keeps it off the clip it happened to land on.
            e.StopPropagation();
        }

        private void CapturePinchPointers()
        {
            _pinchCaptureBuffer.Clear();
            foreach (var pointerId in _pinchPointers.Keys) _pinchCaptureBuffer.Add(pointerId);

            foreach (var pointerId in _pinchCaptureBuffer)
            {
                if (!_view.HasPointerCapture(pointerId)) _view.CapturePointer(pointerId);
            }
        }

        private void TrackPinchMove(PointerMoveEvent e)
        {
            if (!_pinchPointers.ContainsKey(e.pointerId)) return;
            _pinchPointers[e.pointerId] = new float2(e.position.x, e.position.y);

            if (_pinchPointers.Count != 2) return;

            var distance = GetPinchDistance();
            var factor = distance / _pinchStartDistance;
            // якорь - середина между пальцами: кадр под ней остаётся на месте весь жест
            ZoomAnchored(_pinchStartScale * factor, ToViewportX(GetPinchCenter()));
        }

        private void TrackPinchUp(PointerUpEvent e)
        {
            if (!_pinchPointers.Remove(e.pointerId)) return;
            if (_view.HasPointerCapture(e.pointerId)) _view.ReleasePointer(e.pointerId);

            // Dropping from three fingers to two leaves a pair whose distance has nothing to do with
            // the one the zoom was based on - rebased here, or the scale jumps by that ratio.
            if (_pinchPointers.Count == 2)
            {
                _pinchStartDistance = math.max(GetPinchDistance(), 1e-3f);
                _pinchStartScale = _scale;
                return;
            }

            // The survivor keeps panning from where it stands (as EditorInputCameraView's UpdateStart);
            // _gesturePinched stops its release reading as a tap. Only the main area pans this way.
            if (_pinchPointers.Count != 1) return;

            using var enumerator = _pinchPointers.GetEnumerator();
            enumerator.MoveNext();
            var survivor = enumerator.Current;

            _activeArea = TimelineArea.Main;
            _activePointerId = survivor.Key;
            _gesturePinched = true;
            _startPosition = _view.WorldToLocal(survivor.Value).ToFloat2();
            _startScrollerValues = new float2(_view.horizontalScroller.value, _view.verticalScroller.value);
        }

        // A capture taken away is the one way a tracked finger can stop reporting: no up event is
        // coming for it, so the entry has to go now or it wedges every later gesture shut.
        private void TrackPinchCaptureOut(PointerCaptureOutEvent e)
        {
            if (!_pinchPointers.Remove(e.pointerId)) return;
            if (_activePointerId == e.pointerId)
            {
                _activeArea = TimelineArea.None;
                _activePointerId = -1;

                // The second way a gesture ends without an up event - a capture lost to a closing
                // panel or a disappearing element. An abandoned box would otherwise keep crawling on
                // a timeline nobody is holding.
                CancelMarquee();
            }
        }

        private float GetPinchDistance()
        {
            GetPinchPair(out var a, out var b);
            return math.distance(a, b);
        }

        private float2 GetPinchCenter()
        {
            GetPinchPair(out var a, out var b);
            return (a + b) * 0.5f;
        }

        private void GetPinchPair(out float2 a, out float2 b)
        {
            using var enumerator = _pinchPointers.Values.GetEnumerator();
            enumerator.MoveNext();
            a = enumerator.Current;
            enumerator.MoveNext();
            b = enumerator.Current;
        }

        #endregion

        #region Wheel Events

        private void View_OnWheelEvent(WheelEvent e) => OnWheel(e, _view);
        private void ViewHorizontal_OnWheelEvent(WheelEvent e) => OnWheel(e, _viewHorizontal);
        private void ViewVertical_OnWheelEvent(WheelEvent e) => OnWheel(e, _viewVertical);

        private void OnWheel(WheelEvent e, VisualElement view)
        {
            var ctrlHeld = _keybindings.IsHeld(ShortcutId.TimelinePanModifier);
            var shiftHeld = _keybindings.IsHeld(ShortcutId.TimelineZoomModifier);

            if (ctrlHeld)
            {
                // NEGATED: wheel up moves the timeline FORWARD in time (delta.y is positive towards the
                // author). One sign for all six horizontal timelines, as on every other surface here.
                SetHorizontal(_view.horizontalScroller.value - e.delta.y * ConfigData.panWheelSensitivity);

                e.StopPropagation();
                view.focusController.IgnoreEvent(e);
#pragma warning disable CS0618 // Type or member is obsolete
                e.PreventDefault();
#pragma warning restore CS0618 // Type or member is obsolete
            }
            else if (shiftHeld)
            {
                var factor = 1f - e.delta.y * ConfigData.zoomWheelSensitivity;
                // курсор - это и есть якорь; с левой полосы лейнов он по X бессмыслен - там центр
                var anchorX = view == _viewVertical
                    ? ViewportWidth * 0.5f
                    : ToViewportX(new float2(e.mousePosition.x, e.mousePosition.y));
                ZoomAnchored(_scale * factor, anchorX); // ZoomAnchored клэмпит масштаб через SetScale

                e.StopPropagation();
                view.focusController.IgnoreEvent(e);
#pragma warning disable CS0618 // Type or member is obsolete
                e.PreventDefault();
#pragma warning restore CS0618 // Type or member is obsolete
            }
            // без модификаторов - пропускаем нативный вертикальный скролл ScrollView как есть
        }

        #endregion

        #region Scroll Events

        private void View_OnScrollerHorizontal()
        {
            SetHorizontal(_view.horizontalScroller.value);
        }

        private void View_OnScrollerVertical()
        {
            SetVertical(_view.verticalScroller.value);
        }

        private void ViewHorizontal_OnScrollerHorizontal()
        {
            SetHorizontal(_viewHorizontal.horizontalScroller.value);
        }

        private void ViewVertical_OnScrollerVertical()
        {
            SetVertical(_viewVertical.verticalScroller.value);
        }

        // Feedback-loop guard: the side views' scroller ranges differ slightly from _view's (SyncGutters),
        // so a written value can be re-clamped and fire valueChanged back, corrupting _view's value. One
        // flag per axis.
        private bool _updatingHorizontal;
        private bool _updatingVertical;

        // The main view clamps and the side views COPY WHAT CAME OUT, never the value that went in: reading
        // the scroller back is what decides where the end is (Timelines/CLAUDE.md, "The main view CLAMPS").
        private void SetHorizontal(float value)
        {
            if (_updatingHorizontal) return;
            _updatingHorizontal = true;
            _view.horizontalScroller.value = value;
            _viewHorizontal.horizontalScroller.value = _view.horizontalScroller.value;
            _updatingHorizontal = false;
            MarkDirty();
        }

        private void SetVertical(float value)
        {
            if (_updatingVertical) return;
            _updatingVertical = true;
            _view.verticalScroller.value = value;
            _viewVertical.verticalScroller.value = _view.verticalScroller.value;
            _updatingVertical = false;
            MarkDirty();
        }

        #endregion

        #region Click / Scrub

        private readonly Subject<TimelineClickEvent> _onClicked = new();
        private readonly Subject<float> _horizontalAreaScrubbed = new();

        public IObservable<TimelineClickEvent> OnClicked => _onClicked;
        public IObservable<float> HorizontalAreaScrubbed => _horizontalAreaScrubbed;

        private readonly Subject<Unit> _horizontalAreaScrubEnded = new();
        private int _horizontalScrubPointerId = -1;

        /// <summary> A ruler scrub gesture ended: the pointer went up or its capture was lost. </summary>
        public IObservable<Unit> HorizontalAreaScrubEnded => _horizontalAreaScrubEnded;

        private void EndHorizontalScrub(int pointerId)
        {
            if (_horizontalScrubPointerId < 0 || pointerId != _horizontalScrubPointerId) return;
            _horizontalScrubPointerId = -1;
            _horizontalAreaScrubEnded.OnNext(Unit.Default);
        }

        private void RaiseHorizontalScrub(float2 localPosition)
        {
            var contentX = ToContentX(_viewHorizontal.horizontalScroller.value) + localPosition.x;
            _horizontalAreaScrubbed.OnNext(contentX);
        }

        private void RaiseClicked(TimelineArea area, float2 localPosition)
            => _onClicked.OnNext(new TimelineClickEvent(ContentPositionOf(area, localPosition), area));

        /// <summary> A pointer position local to one of the three views, in the content-pixel space
        /// that view's drawers draw in - what TimelineClickEvent carries and what the marquee
        /// resolves its cells from, so a box catches exactly what a click on the same pixel would. </summary>
        private float2 ContentPositionOf(TimelineArea area, float2 localPosition)
        {
            float2 scrollerOffset;
            switch (area)
            {
                case TimelineArea.Horizontal:
                    scrollerOffset = new float2(ToContentX(_viewHorizontal.horizontalScroller.value), 0f);
                    break;
                case TimelineArea.Vertical:
                    scrollerOffset = new float2(0f, _viewVertical.verticalScroller.value);
                    break;
                case TimelineArea.Main:
                    scrollerOffset = new float2(ToContentX(_view.horizontalScroller.value),
                        _view.verticalScroller.value);
                    break;
                case TimelineArea.None:
                default:
                    throw new ArgumentOutOfRangeException(nameof(area), area, null);
            }

            return scrollerOffset + localPosition;
        }

        #endregion

        #region Focus / Reset (buttons)

        // Separate from RegisterDrawer, which is z-order only: Focus() needs the arrow's PixelsPerFrame to
        // turn a frame into pixels.
        private TimeArrowDrawer _timeArrow;

        /// <summary>
        /// Регистрирует маркер (курсор времени). Вызывай отдельно от RegisterDrawer -
        /// тот вызов остаётся ответственным только за участие в Draw()/z-порядке слоёв.
        /// </summary>
        public void SetTimeArrow(TimeArrowDrawer timeArrow)
        {
            _timeArrow = timeArrow;
            RefreshTimeLabel();
        }

        // Driven off the MarkArrowDirty redraw, not TimeArrowDrawer.CurrentFrameChanged: that is the
        // user-edit channel and stays silent on the playback path (Timelines/CLAUDE.md, "timeline-time
        // label").

        /// <summary> Writes the playhead's frame into "timeline-time-label", if this timeline has
        /// both. A timeline with no playhead of its own (the Prefab one) shows an em dash. </summary>
        private void RefreshTimeLabel()
        {
            if (_timeLabel == null) return;

            var frame = _timeArrow?.CurrentFrame ?? FrameRules.NoFrame;
            // The written flag forces the FIRST write: a plain equality guard would leave a Prefab timeline
            // (no arrow) showing its authored text forever.
            if (_timeLabelWritten && frame == _shownTimeLabelFrame) return; // a text write is layout plus text shaping

            _shownTimeLabelFrame = frame;
            _timeLabelWritten = true;

            if (frame == FrameRules.NoFrame)
            {
                _timeLabel.text = "—";
                return;
            }

            var source = TimeFormat;
            var format = TimeTextFormatter.ForReadout(source?.Format ?? TimelineTimeFormat.Frames);
            _timeLabel.text = TimeTextFormatter.Format(frame,
                source?.Framerate ?? TimelineTimeFormatBinding.FallbackFramerate, format, 1);
        }

        // Supplied by the concrete timeline rather than injected, because this class deliberately
        // knows nothing about GameData - the same reason TimelineBeatBinding is a helper each view
        // owns instead of a member here. Null keeps the readout counting frames.

        /// <summary> What language this timeline's own playhead readout counts in. </summary>
        protected virtual ITimelineTimeFormatSource TimeFormat => null;

        /// <summary> Shows/hides the button row and whatever else a view passes (the Prefab breadcrumb).
        /// They are siblings of the body, so a view swapping the body for a placeholder must hide them
        /// explicitly. </summary>
        protected void SetChromeVisible(bool visible, params VisualElement[] extra)
        {
            var display = visible ? DisplayStyle.Flex : DisplayStyle.None;

            // The hint outlives hidden chrome: a placeholder is exactly when the author needs to be told
            // what this timeline is, so every child of the strip hides EXCEPT the hint.
            if (Toolbar != null)
            {
                Toolbar.style.display = DisplayStyle.Flex;
                foreach (var child in Toolbar.Children())
                    child.style.display = child is IHintButton ? DisplayStyle.Flex : display;
            }

            if (extra == null) return;
            for (var i = 0; i < extra.Length; i++)
                if (extra[i] != null)
                    extra[i].style.display = display;
        }

        /// <summary> Scrolls the main viewport to centre the frame. Needs the arrow set via SetTimeArrow
        /// (for PixelsPerFrame); a no-op without it. </summary>
        public void Focus(int frame)
        {
            if (_timeArrow == null) return;

            var contentX = FromContentX((frame + ContentOffsetFrames) * _timeArrow.PixelsPerFrame * _scale);
            var viewportWidth = _view.contentViewport.layout.width;
            if (float.IsNaN(viewportWidth)) viewportWidth = 0f; // layout ещё не посчитан - прижмёмся к левому краю

            SetHorizontal(contentX - viewportWidth * 0.5f);
        }

        /// <summary> Scrolls the main viewport to centre the lane's middle; the vertical twin of
        /// Focus(frame). </summary>
        public void FocusLane(int lane)
        {
            var laneHeight = ConfigData.laneHeight;
            var contentY = (lane - MinLane) * laneHeight + laneHeight * 0.5f;
            var viewportHeight = _view.contentViewport.layout.height;
            if (float.IsNaN(viewportHeight)) viewportHeight = 0f; // layout ещё не посчитан - прижмёмся к верхнему краю

            SetVertical(contentY - viewportHeight * 0.5f);
        }

        // Lane 0 is NOT the top of the content: MinLane follows the level's own lowest layer, so a
        // level authored on layers -40..10 opens forty lanes above zero. Vertical scroll 0 shows
        // MinLane, which is why a freshly loaded level needs this instead of nothing at all.

        /// <summary> Scrolls so the given lane sits at the TOP edge of the viewport (FocusLane
        /// centres it instead). Clamped by the scroller, so a lane above MinLane just pins the top. </summary>
        public void FocusLaneTop(int lane)
        {
            SetVerticalDeferred((lane - MinLane) * ConfigData.laneHeight);
        }

        private void OnFocusMarkerClicked()
        {
            if (_timeArrow == null) return;
            Focus(_timeArrow.CurrentFrame);
        }

        /// <summary> Holding the frame readout keeps the view centred on the arrow every frame. The first
        /// follow fires after ConfigData.focusMarkerHoldDelay, so a short tap only centres once on release.
        /// </summary>
        private void StartFocusMarkerFollow()
        {
            _focusMarkerFollow?.Pause();
            var delayMs = (long)(ConfigData.focusMarkerHoldDelay * 1000);
            // Scheduled on Root rather than on the readout: the box is inside the body a
            // placeholder swaps out (Local/Prefab), and a scheduled item on a hidden element stops
            // ticking - which would strand a hold that outlived the thing it started on.
            _focusMarkerFollow = Root.schedule.Execute(FollowMarker).StartingIn(delayMs).Every(1);
        }

        private void StopFocusMarkerFollow()
        {
            _focusMarkerFollow?.Pause();
            _focusMarkerFollow = null;
        }

        private void FollowMarker()
        {
            if (_timeArrow == null) return;
            Focus(_timeArrow.CurrentFrame);
        }

        // The ticker lives here because the scroll does (SetHorizontal/SetVertical clamp against this view's
        // ranges); each gesture hands over its own refresh. The pointer is kept in WORLD space, since the
        // viewport is what moves. Scheduled on Root: a scheduled item on a hidden element stops ticking.

        private IVisualElementScheduledItem _edgeScroll;
        private Action _edgeScrollRefresh;
        private Vector2 _edgeScrollPointerWorld;
        private long _edgeScrollLastMs;

        /// <summary> Start pulling the view while <paramref name="pointerWorld"/> sits near an
        /// edge. <paramref name="refresh"/> re-runs the gesture against the moved content. </summary>
        public void BeginEdgeScroll(Vector2 pointerWorld, float delaySeconds, Action refresh)
        {
            EndEdgeScroll();

            if (_timelineSettings == null) return;

            _edgeScrollRefresh = refresh;
            _edgeScrollPointerWorld = pointerWorld;
            _edgeScrollLastMs = 0;

            var delayMs = (long)math.max(delaySeconds, 0f) * 1000;
            _edgeScroll = Root.schedule.Execute(TickEdgeScroll).StartingIn(delayMs).Every(1);
        }

        /// <summary> Where the pointer is now. Cheap enough to call on every move. </summary>
        public void UpdateEdgeScroll(Vector2 pointerWorld) => _edgeScrollPointerWorld = pointerWorld;

        /// <summary> The gesture ended, was cancelled, or lost the pointer. </summary>
        public void EndEdgeScroll()
        {
            _edgeScroll?.Pause();
            _edgeScroll = null;
            _edgeScrollRefresh = null;
        }

        private void TickEdgeScroll()
        {
            var viewport = _view.contentViewport;
            var size = new float2(viewport.layout.width, viewport.layout.height);
            if (float.IsNaN(size.x) || float.IsNaN(size.y)) return;

            // The first tick establishes the clock rather than travelling on it: the delay
            // before the schedule fires would otherwise read as one enormous frame.
            var nowMs = (long)(Time.realtimeSinceStartup * 1000f);
            var deltaMs = _edgeScrollLastMs == 0 ? 0 : nowMs - _edgeScrollLastMs;
            _edgeScrollLastMs = nowMs;
            if (deltaMs <= 0) return;

            var local = viewport.WorldToLocal(_edgeScrollPointerWorld).ToFloat2();
            var velocity = TimelineEdgeScroll.ResolveVelocity(local, size,
                _timelineSettings.EdgeScrollBandPx, _timelineSettings.EdgeScrollSpeedPx);
            if (BHMath.Approximately(velocity, float2.zero)) return;

            var step = velocity * (deltaMs / 1000f);
            if (math.abs(step.x) > 0f) SetHorizontal(_view.horizontalScroller.value + step.x);
            if (math.abs(step.y) > 0f) SetVertical(_view.verticalScroller.value + step.y);

            _edgeScrollRefresh?.Invoke();
        }

        // Resets ZOOM AND SCROLL (the tooltip's promise), this timeline only: scale and scrollers are its
        // own. Deferred, since the scroller's range lags the new scale by a frame (as
        // SetHorizontalDeferred).

        /// <summary> The reset button: this timeline back to its default zoom, scrolled to its
        /// own start. Virtual so a concrete view can add to it through base.Reset(). </summary>
        protected virtual void Reset()
        {
            SetScale(ConfigData.defaultScale);
            SetHorizontalDeferred(0f);
            SetVerticalDeferred(0f);
        }

        private void OnResetClicked()
        {
            Reset();
        }

        #endregion

        #region Keyboard navigation (arrow keys)

        private readonly List<TimelineItem> _navigationItems = new(128);
        private readonly List<TimelineItem> _navigationOrigins = new(8);

        // A width for TEXT, not frames: the label slides to the visible left edge, so what matters is the
        // pixels left to read a name at any zoom. 4x MinLabelWidthPx, below which no label is drawn at all.
        // A narrower item is revealed whole (TimelineItemGeometry.TryResolveRevealScrollX).
        private const float RevealWidthPx = 96f;

        private TimelineItem _pendingReveal;
        private bool _hasPendingReveal;

        /// <summary> Every item this timeline currently draws - the pool one arrow press picks its
        /// target from. Empty (the default) means this timeline has no arrow navigation. </summary>
        protected virtual void CollectNavigationItems(List<TimelineItem> buffer)
        {
        }

        /// <summary> The items selected right now - what one arrow press steps FROM. Empty means
        /// nothing is selected here, and the press belongs to nobody. </summary>
        protected virtual void CollectNavigationOrigins(List<TimelineItem> buffer)
        {
        }

        /// <summary> Selects the item navigation landed on. Each timeline routes this into its own
        /// selection domain, replacing the selection rather than adding to it: an arrow moves what
        /// is picked, it never extends it (that is Ctrl+click's job). </summary>
        protected virtual void NavigateToItem(int id)
        {
        }

        // KeyDown goes to the UI Toolkit FOCUS holder and nothing here is focusable, so the BODY is made
        // focusable; that also decides who owns the arrows against the hierarchy. The handler sits on Root
        // in the capture phase so nothing swallows it first (same wiring as RawView and FrameHierarchyView).
        private void RegisterKeyboardNavigation()
        {
            _view.focusable = true;
            _view.SubscribeCallback<PointerDownEvent>(OnFocusForNavigation, TrickleDown.TrickleDown).AddTo(Disposables);
            Root.SubscribeCallback<KeyDownEvent>(OnNavigationKeyDown, TrickleDown.TrickleDown).AddTo(Disposables);
        }

        // Focus is taken on the way DOWN and without consuming the press: every gesture this
        // timeline has (pan, pinch, a clip drag, a click that selects) still gets its own pointer
        // events, and the focus only decides where the KEYBOARD goes afterwards.
        private void OnFocusForNavigation(PointerDownEvent e)
        {
            if (UIFocusUtils.IsFocusInside(_view)) return;
            _view.Focus();
        }

        // The BODY rather than Root is the whole guard: whether an unselected Tab hides itself or only its
        // content is UI Toolkit's business. It also covers the timelines that swap the body for a
        // placeholder.
        private void OnNavigationKeyDown(KeyDownEvent evt)
        {
            if (!_view.IsDisplayedInHierarchy()) return; // an unselected tab, or a closed bottom panel
            // A focused field owns its own caret keys, and a live preview avatar owns the arrows
            // outright - they are bound to Move alongside WASD.
            if (!EditorInputRoles.ResolveTimelineNavigation(_avatar.Active, UIFocusUtils.IsEditingText(Root)))
                return;

            TimelineDirection direction;
            if (_keybindings.Matches(evt, ShortcutId.NavigateUp)) direction = TimelineDirection.Up;
            else if (_keybindings.Matches(evt, ShortcutId.NavigateDown)) direction = TimelineDirection.Down;
            else if (_keybindings.Matches(evt, ShortcutId.NavigateLeft)) direction = TimelineDirection.Left;
            else if (_keybindings.Matches(evt, ShortcutId.NavigateRight)) direction = TimelineDirection.Right;
            else return;

            _navigationOrigins.Clear();
            CollectNavigationOrigins(_navigationOrigins);
            if (_navigationOrigins.Count == 0) return; // nothing selected - the press is not ours

            _navigationItems.Clear();
            CollectNavigationItems(_navigationItems);

            if (TimelineNavigationMath.TryFindTarget(_navigationItems, _navigationOrigins, direction,
                    ConfigData.pixelsPerFrame, ConfigData.laneHeight, out var target))
            {
                NavigateToItem(target.Id);
                ScrollIntoView(target);
            }

            // Consumed even when the cone was empty: the selection is on this timeline, so the arrow
            // belongs to it either way - letting it through would scroll the ScrollView instead.
            evt.StopPropagation();
        }

        // A reveal from another surface (SelectionRevealService) is remembered and carried out when the tab
        // returns: a hidden subtree's layout is frozen and its viewport reads NaN.

        /// <summary> Brings an item into view now if this timeline is on screen, and on its next
        /// appearance if it is not. Never touches which tab is up - that is the author's. </summary>
        public void RequestScrollIntoView(in TimelineItem item)
        {
            if (IsOnScreen && !float.IsNaN(_view.contentViewport.layout.width))
            {
                _hasPendingReveal = false;
                ScrollIntoView(item);
                return;
            }

            _pendingReveal = item;
            _hasPendingReveal = true;
        }

        // Horizontally this reveals a READABLE EDGE, not the item's start: an object longer than the
        // viewport would otherwise drag the author to its first frame. Vertically it is just the lane.

        /// <summary> Scrolls by the least it takes to make an item readable (its name horizontally, the
        /// whole lane vertically), and not at all if it already is - unlike Focus/FocusLane, which always
        /// centre. </summary>
        protected void ScrollIntoView(in TimelineItem item)
        {
            var frameWidth = FrameWidth;
            var laneHeight = ConfigData.laneHeight;
            if (frameWidth < 1e-3f || laneHeight < 1e-3f) return;

            var left = FromContentX((item.StartX + ContentOffsetFrames) * frameWidth);
            var right = left + item.Width * frameWidth;
            var top = (item.Lane - MinLane) * laneHeight;
            var bottom = top + laneHeight;

            var viewportWidth = _view.contentViewport.layout.width;
            var viewportHeight = _view.contentViewport.layout.height;
            if (float.IsNaN(viewportWidth)) viewportWidth = 0f; // layout not computed yet
            if (float.IsNaN(viewportHeight)) viewportHeight = 0f;

            var scrollX = _view.horizontalScroller.value;
            var scrollY = _view.verticalScroller.value;

            if (TimelineItemGeometry.TryResolveRevealScrollX(left, right, scrollX, viewportWidth,
                    RevealWidthPx, out var revealX))
                SetHorizontal(revealX);

            // Top wins over bottom for a lane taller than the viewport, which only a badly
            // configured laneHeight produces: showing where the lane starts is the half that has
            // the item in it.
            if (top < scrollY) SetVertical(top);
            else if (bottom > scrollY + viewportHeight) SetVertical(bottom - viewportHeight);
        }

        #endregion

        #region Marquee (box selection)

        // Bubble phase, beside the pan it replaces: the items drawer stands down under the Marquee tool, so
        // a box started over a clip still reaches this view. A second TrickleDown listener would race two
        // state machines over one press.

        private TimelineMarqueeDrawer _marqueeDrawer;

        // Allocated once and kept, like every other per-rebuild buffer here (see _rebuildBuffer):
        // a gesture ends and starts again dozens of times a minute.
        private NativeList<int> _marqueeQueryResults;
        private readonly List<int> _marqueeIds = new(64);

        /// <summary> Whether a box is the thing a primary drag on THIS timeline draws right now. </summary>
        protected bool MarqueeToolActive => ActiveTool == TimelineToolMode.Marquee;

        /// <summary> Gives this timeline the Marquee tool. Call it LAST of the drawer registrations -
        /// registration order is z-order, and the box belongs over the clips and the playhead. </summary>
        protected void RegisterMarquee(TimelineMarqueeDrawer drawer)
        {
            _marqueeDrawer = drawer;
            _marqueeQueryResults = new NativeList<int>(64, Allocator.Persistent);
            RegisterDrawer(drawer);

            // The tool is global, so this fires on all six timelines at once - which is why both
            // the transition test and the visibility guard in OnToolModeChanged are load-bearing.
            Disposables.Add(_keybindings.SubscribeCancel(OnMarqueeCancelPressed));
        }

        private void UpdateMarquee(float2 contentPosition)
        {
            _marqueeHasRect = TimelineMarqueeMath.TryResolve(_marqueeStartContent, contentPosition,
                FrameWidth, ConfigData.laneHeight, ContentOffsetFrames, MinLane, MaxLane,
                FrameRules.MinFrame, LastFrame, out _marqueeRect);

            if (_marqueeHasRect) _marqueeDrawer.Show(_marqueeRect);
            else _marqueeDrawer.Hide();
        }

        /// <summary> Drops a box in flight without committing it. </summary>
        private void CancelMarquee()
        {
            if (!_marqueeActive) return;

            _marqueeActive = false;
            _marqueeHasRect = false;
            _marqueeDrawer?.Hide();
            EndEdgeScroll();
        }

        // The box is anchored in CONTENT space and the pointer in SCREEN space, so an
        // autoscroll moves the far corner without the pointer moving at all - recomputing it
        // from the pointer's last local position is what makes the box grow as the view runs.
        private void RefreshMarqueeAfterScroll()
        {
            if (!_marqueeActive) return;
            UpdateMarquee(ContentPositionOf(_marqueeArea, _marqueeLocal));
        }

        private void CommitMarquee(in TimelineMarqueeMath.MarqueeRect rect)
        {
            QueryTimeline(TimelineMarqueeMath.ToQueryViewport(rect), _marqueeQueryResults);

            _marqueeIds.Clear();
            for (var i = 0; i < _marqueeQueryResults.Length; i++)
                _marqueeIds.Add(_marqueeQueryResults[i]);

            if (_marqueeIds.Count == 0) return;
            OnMarqueeSelected(_marqueeIds);
        }

        // A LADDER: the first Escape drops a box being drawn, the second clears what earlier boxes
        // collected. SubscribeCancel consumes nothing, so every other Escape handler still runs.
        private void OnMarqueeCancelPressed()
        {
            if (!IsOnScreen) return;

            if (_marqueeActive)
            {
                CancelMarquee();
                return;
            }

            if (MarqueeToolActive) ClearMarqueeSelection();
        }

        /// <summary> Every item whose rectangle TOUCHED the box. A marquee ALWAYS ADDS to the
        /// selection and never clears it, so an implementation selects and never deselects. The list
        /// is reused between gestures - read it synchronously, never store the reference. </summary>
        protected virtual void OnMarqueeSelected(IReadOnlyList<int> ids)
        {
        }

        /// <summary> Drops this timeline's own selection: Escape under the Marquee tool, and leaving
        /// the tool. Separate from the hook above because the two selections the Events timeline
        /// keeps are cleared together and filled apart. </summary>
        protected virtual void ClearMarqueeSelection()
        {
        }

        #endregion

        #region Tool mode / snapping

        /// <summary> Which of the three tools this timeline can honour. Selection-only by default;
        /// a timeline whose items carry a real span overrides it. </summary>
        protected virtual TimelineToolModeMask SupportedModes => TimelineToolModeMask.Selection;

        /// <summary> Which slot of <see cref="TimelineToolModeService"/> this timeline's own tool
        /// lives in. Every concrete view answers, including the Beat window's strip, which has no
        /// tab to be addressed by. </summary>
        protected abstract TimelineToolScope ToolScope { get; }

        /// <summary> The tool a gesture on THIS timeline performs right now - this timeline's own
        /// mode folded through what it supports. </summary>
        protected TimelineToolMode ActiveTool => _toolMode.Resolve(ToolScope, SupportedModes);

        protected bool SnapEnabled => _toolMode.SnapEnabled;

        /// <summary> Pixels one frame occupies at the current zoom. </summary>
        protected float FrameWidth => ConfigData.pixelsPerFrame * _scale;

        private void SetupToolButtons()
        {
            // A radio group of plain Buttons plus one independent toggle, exactly like the gizmo
            // row in EditorView - ButtonMaskGroupWrapper models N independent toggles, which this
            // is not.
            Subscribe(_toolSelection, TimelineToolMode.Selection);
            Subscribe(_toolEdges, TimelineToolMode.Edges);
            Subscribe(_toolScissors, TimelineToolMode.Scissors);
            Subscribe(_toolMarquee, TimelineToolMode.Marquee);

            _toolMode.OnModeChanged.Subscribe(OnToolModeChanged).AddTo(Disposables);
            RefreshToolButtons(_toolMode.GetMode(ToolScope));

            if (_toolSnap != null)
            {
                _toolSnap.SetCheckedPseudoState(_toolMode.SnapEnabled);
                _toolSnap.SubscribeCallback<ClickEvent>(_ => _toolMode.ToggleSnap()).AddTo(Disposables);
                _toolMode.OnSnapChanged.Subscribe(_toolSnap.SetCheckedPseudoState).AddTo(Disposables);
            }

            // Separate from the magnet above (content vs MUSIC): one button for both would let the nearer of
            // two unrelated answers win a drag. Null on a tab that carries neither.
            if (_toolBeatSnap != null)
            {
                _toolBeatSnap.SetCheckedPseudoState(_toolMode.BeatSnapEnabled);
                _toolBeatSnap.SubscribeCallback<ClickEvent>(_ => _toolMode.ToggleBeatSnap()).AddTo(Disposables);
                _toolMode.OnBeatSnapChanged.Subscribe(_toolBeatSnap.SetCheckedPseudoState).AddTo(Disposables);
            }

            // The toggle changes what the grid CATCHES, not what it looks like - but a view still
            // gets told, since one of them (Local) has to re-collect what it draws in its own space.
            _toolMode.OnBeatSnapChanged.Subscribe(_ => OnBeatGridChanged()).AddTo(Disposables);

            // One write plus a Clear, not one per object (HierarchyExpansion). Null on a timeline that folds
            // nothing.
            if (_toolExpansionCycle != null && Expansions != null)
            {
                RefreshExpansionButton();
                _toolExpansionCycle.SubscribeCallback<ClickEvent>(_ => OnExpansionCycleClicked())
                    .AddTo(Disposables);
                // Pushed as well as written: the mode also moves from the OTHER synced surface, and the
                // settings screen's partial mask moves no mode but changes what this timeline draws.
                Expansions.Changed.Subscribe(_ => RefreshExpansionButton()).AddTo(Disposables);

                // Captured once rather than read per gesture, unlike the hierarchy's per-row
                // holds: this button outlives every press, so a lengthened delay reaches it when
                // the editor next opens.
                if (MaskWindow != null && SelectionSettings != null)
                {
                    _cycleLongPress = new LongPressGesture(_toolExpansionCycle,
                        SelectionSettings.LongPressDelay, SelectionSettings.LongPressMoveThreshold,
                        _ => OnExpansionCycleHeld());
                    _cycleLongPress.AddTo(Disposables);
                }
            }

            return;

            void Subscribe(Button button, TimelineToolMode mode)
            {
                if (button == null) return;
                button.SubscribeCallback<ClickEvent>(_ => _toolMode.SetMode(ToolScope, mode))
                    .AddTo(Disposables);
            }
        }

        // Leaving the Marquee tool clears nothing: a box selects, and the next gesture acts on what it
        // caught.
        private void OnToolModeChanged(TimelineToolScope scope)
        {
            if (scope != ToolScope) return;

            RefreshToolButtons(_toolMode.GetMode(ToolScope));

            var tool = ActiveTool;

            // A box in flight is DROPPED rather than committed - it is a preview of a selection
            // the author has just stopped asking for. Same call the items drawer makes when a
            // pinch interrupts a drag. What it already COLLECTED stays selected.
            if (tool != TimelineToolMode.Marquee) CancelMarquee();

            OnToolChanged(tool);
        }

        private void RefreshToolButtons(TimelineToolMode mode)
        {
            _toolSelection?.SetCheckedPseudoState(mode == TimelineToolMode.Selection);
            _toolEdges?.SetCheckedPseudoState(mode == TimelineToolMode.Edges);
            _toolScissors?.SetCheckedPseudoState(mode == TimelineToolMode.Scissors);
            _toolMarquee?.SetCheckedPseudoState(mode == TimelineToolMode.Marquee);
        }

        /// <summary> The fold state this timeline draws by, or null for a timeline whose rows are
        /// not objects and therefore form no tree. </summary>
        protected virtual ExpansionService Expansions => null;

        /// <summary> The window this timeline's fold button opens on a hold, or null for a
        /// timeline that folds nothing. Paired with <see cref="Expansions"/> and overridden by
        /// the same two views. </summary>
        protected virtual ExpansionMaskView MaskWindow => null;

        /// <summary> The accessibility pair the hold above is timed by. </summary>
        protected virtual EditorSelectionSettings SelectionSettings => null;

        // Which Expansions instance this timeline folds by. ExpansionService.Timeline resolves off
        // ActivePrefabId on read: right for the Prefab timeline, wrong for the Level one, which keeps
        // drawing Level.Game while a template is open. That view overrides this.

        /// <summary> The fold state this timeline's own rows answer to. </summary>
        protected virtual HierarchyExpansion Expansion => Expansions?.Timeline;

        // THE CLASS REPORTS THE MODE, which is what pressing the button writes - the contract the
        // bool `:checked` carried, kept across the move to three rungs. A button reporting
        // "something, somewhere, is folded" would be unpressable into an off state.
        private void RefreshExpansionButton()
            => ExpansionButtonClasses.Apply(_toolExpansionCycle, Expansion.Mode);

        private void OnExpansionCycleClicked()
        {
            if (_cycleLongPressFired)
            {
                _cycleLongPressFired = false;
                return;
            }

            Expansion.Cycle();
            Expansions.Notify();
        }

        private void OnExpansionCycleHeld()
        {
            _cycleLongPressFired = true;
            MaskWindow.Show();
        }

        /// <summary> Called with the tool this timeline actually ends up in whenever the global one
        /// changes - concrete views push it into their own TimelineItemsDrawer. </summary>
        protected virtual void OnToolChanged(TimelineToolMode tool)
        {
        }

        /// <summary> Beat snapping was toggled - a view drawing the grid rebuilds it (see
        /// TimelineBeatBinding). Does nothing by default: a timeline without a grid has nothing to
        /// rebuild. </summary>
        protected virtual void OnBeatGridChanged()
        {
        }

        /// <summary> Frames a drag may snap onto: the playhead (if any) and the scope's two bounds; views
        /// add clip edges and markers. Rebuilt once per gesture, never per pointer-move. </summary>
        protected virtual void CollectSnapFrames(List<int> buffer)
        {
            if (_timeArrow != null) TimelineSnapMath.AddCandidate(buffer, _timeArrow.CurrentFrame);
            TimelineSnapMath.AddCandidate(buffer, 0);
        }

        /// <summary> Refills the snap candidate set. Call once when a gesture starts. </summary>
        protected void RebuildSnapCandidates()
        {
            _snapCandidates.Clear();
            if (!_toolMode.SnapEnabled) return;
            CollectSnapFrames(_snapCandidates);
            TimelineSnapMath.Seal(_snapCandidates); // TrySnap binary-searches it - see that file's header
        }

        /// <summary> Snaps one frame against the candidates collected for the running gesture.
        /// Returns the input rounded when snapping is off or nothing is close enough. </summary>
        protected int SnapFrame(float desiredFrame)
        {
            if (!_toolMode.SnapEnabled) return (int)math.round(desiredFrame);
            return TimelineSnapMath.TrySnap(desiredFrame, _snapCandidates, FrameWidth, _snapThresholdPx,
                out var snapped)
                ? snapped
                : (int)math.round(desiredFrame);
        }

        /// <summary> Snaps a whole span being moved - both edges compete, closest wins. Returns the
        /// snapped start frame. </summary>
        protected int SnapSpanStart(float desiredStart, int duration)
        {
            if (!_toolMode.SnapEnabled) return (int)math.round(desiredStart);
            return TimelineSnapMath.TrySnapSpan(desiredStart, duration, _snapCandidates, FrameWidth,
                _snapThresholdPx, out var snapped)
                ? snapped
                : (int)math.round(desiredStart);
        }

        #endregion

        private float2 _sizeDelta;
        private float _scale;

        // What the author ASKED for, beside what the floor allows: the floor moves with the content (Local
        // collapses to one frame on unbind), so re-clamping _scale itself reset the zoom whenever the
        // selection cleared. Clamping the REQUEST makes a temporary collapse lossless.
        private float _requestedScale;

        public float2 SizeDelta => _sizeDelta;

        // Zoom is HORIZONTAL ONLY by decision: scaling lanes shrank the layer/track labels out of
        // legibility. laneHeight is what a lane measures at any zoom; no drawer multiplies Y by Scale.

        /// <summary> Multiplier on the ScrollView's own per-notch wheel step. 1 is the engine's
        /// default; a timeline whose lanes are shorter than everyone else's narrows it. </summary>
        protected virtual float WheelScrollScale => 1f;

        /// <summary> Horizontal zoom. Applies to the time axis only - see ContentSize. </summary>
        public float Scale => _scale;

        /// <summary> Full content size in pixels: the frame axis zoomed, the lane axis never. </summary>
        public float2 ContentSize => new(_sizeDelta.x * _scale, _sizeDelta.y);

        /// <summary> Inclusive lower bound of the currently shown lane range. </summary>
        public int MinLane { get; private set; }

        /// <summary> Exclusive upper bound of the currently shown lane range (last real lane is MaxLane - 1). </summary>
        public int MaxLane { get; private set; }

        /// <summary> Extra scrollable frames BEFORE the first frame, so a handle centred on it is not
        /// half-clipped and "fit all" needs no scrollbar sliver for the overhang. Nothing can be added
        /// there. </summary>
        public int StartPadFrames { get; private set; }

        // The pad is not the whole conversion: content pixels start at the padded region, frames at
        // FrameRules.MinFrame, so frame->pixel adds the DIFFERENCE. Drawers and hit tests read this one,
        // never StartPadFrames.

        /// <summary> What every frame-&gt;pixel conversion adds and every pixel-&gt;frame conversion
        /// subtracts: the reserved pad, measured from the timeline's own first frame. </summary>
        public int ContentOffsetFrames => StartPadFrames - FrameRules.MinFrame;

        /// <summary> How many frames the timeline itself holds - neither pad included. </summary>
        public int FrameCount { get; private set; } = FrameRules.MinFrameDuration;

        /// <summary> The timeline's own last frame, which is what a ruler may label. </summary>
        public int LastFrame => FrameRules.LastFrameOf(FrameCount);

        // In pixels, because a label is measured in pixels while a frame shrinks with zoom. Applied as
        // padding on the content containers, so drawers need not know; scroller<->content conversions go
        // through ToContentX/FromContentX, the only sanctioned crossings.

        /// <summary> On-screen pixels of room reserved BEFORE the first frame, for the overhang of
        /// a mark centred on it. </summary>
        public float StartReservePx { get; private set; }

        /// <summary> The same past the last frame. </summary>
        public float EndReservePx { get; private set; }

        /// <summary> Reserves room at both ends so a drawer's overhang stays whole and reachable.
        /// Does NOT widen the frame axis - <see cref="ContentSize"/> is unchanged. </summary>
        public void SetEdgeReservePx(float startPx, float endPx)
        {
            startPx = math.max(startPx, 0f);
            endPx = math.max(endPx, 0f);
            if (math.abs(startPx - StartReservePx) < 0.5f && math.abs(endPx - EndReservePx) < 0.5f) return;

            StartReservePx = startPx;
            EndReservePx = endPx;
            UpdateContainers();
        }

        /// <summary> A scroller offset (or any x measured from the scroll origin) in the space the
        /// drawers draw in. </summary>
        public float ToContentX(float scrollerX) => scrollerX - StartReservePx;

        /// <summary> The inverse: a drawn x back into scroller space. </summary>
        public float FromContentX(float contentX) => contentX + StartReservePx;

        public void SetSizeHorizontal(int value, int startPadFrames = 0, int endPadFrames = 0)
        {
            StartPadFrames = startPadFrames;
            FrameCount = math.max(value, FrameRules.MinFrameDuration);

            // A COUNT plus a COUNT: the content is as many frames as the timeline holds, plus the
            // reserved pads. The origin does not enter here - it enters through ContentOffsetFrames.
            _sizeDelta.x = (value + startPadFrames + endPadFrames) * ConfigData.pixelsPerFrame;
            ReclampScale(); // a shorter level can raise the floor above where the zoom currently sits
            UpdateContainers();
        }

        /// <summary> Sets the vertical range to an ACTUAL [minLane, maxLane), which maps 1:1 to object Layer
        /// and can be negative; lane-to-pixel conversions are relative to MinLane, not 0. Do not mix with
        /// SetSizeVertical. </summary>
        public void SetLaneRange(int minLane, int maxLane)
        {
            MinLane = minLane;
            MaxLane = maxLane;
            _sizeDelta.y = (maxLane - minLane) * ConfigData.laneHeight;
            UpdateContainers();
        }

        public void SetSizeVertical(int value)
        {
            MinLane = 0;
            MaxLane = value;
            _sizeDelta.y = value * ConfigData.laneHeight;
            UpdateContainers();
        }

        public void SetSize(int2 value)
        {
            SetSizeHorizontal(value.x);
            SetSizeVertical(value.y);
        }

        public void SetScale(float value)
        {
            _requestedScale = value;
            _scale = math.clamp(value, ResolveMinScale(), ConfigData.maxScale);
            UpdateContainers();
        }

        // The floor is the fit itself, recomputed from content and viewport: a fixed one strands a long
        // level or shrinks a short one to a sliver. ConfigData.minScale is the ABSOLUTE floor for the
        // degenerate cases (no layout yet, no content).

        /// <summary> Smallest zoom currently allowed: the one at which the whole timeline exactly
        /// fills the viewport. </summary>
        private float ResolveMinScale()
        {
            var contentWidth = _sizeDelta.x;
            var viewportWidth = ViewportWidth;
            if (contentWidth <= 1e-3f || viewportWidth <= 1e-3f) return ConfigData.minScale;

            return math.clamp(viewportWidth / contentWidth, ConfigData.minScale, ConfigData.maxScale);
        }

        /// <summary> Re-applies the current zoom against a floor that just moved - the level got
        /// longer or shorter, or the viewport was resized. </summary>
        // Re-clamps the REQUEST, not the current value - see _requestedScale. Assigning through
        // SetScale would overwrite the request with whatever the last clamp produced, which is
        // the whole defect this exists to remove.
        private void ReclampScale()
        {
            _scale = math.clamp(_requestedScale, ResolveMinScale(), ConfigData.maxScale);
            UpdateContainers();
        }

        /// <summary> Main viewport width in px, 0 while its layout is still unresolved. </summary>
        private float ViewportWidth
        {
            get
            {
                var width = _view.contentViewport.layout.width;
                return float.IsNaN(width) ? 0f : width;
            }
        }

        /// <summary> Panel-space point -> x inside the MAIN viewport, clamped to it. The three
        /// ScrollViews share one horizontal offset, so the ruler's x is the content's x. </summary>
        private float ToViewportX(float2 panelPosition)
        {
            var local = _view.contentViewport.WorldToLocal(new Vector2(panelPosition.x, panelPosition.y));
            return float.IsNaN(local.x) ? 0f : math.clamp(local.x, 0f, ViewportWidth);
        }

        // Content pixels scale linearly with Scale, so scaling the scroll offset by the same ratio holds the
        // frame under the anchor; a bare SetScale zooms about the left edge and slides content from the
        // cursor.

        /// <summary> Sets the zoom while keeping whatever sits at anchorX (px from the viewport's
        /// left edge) exactly there. </summary>
        private void ZoomAnchored(float value, float anchorX)
        {
            var before = _scale;
            SetScale(value);
            if (Mathf.Approximately(_scale, before)) return; // hit min/maxScale - nothing moved

            var contentX = ToContentX(_view.horizontalScroller.value) + anchorX;
            SetHorizontalAnchorDeferred(contentX * (_scale / before), anchorX);
        }

        // A Scroller clamps to a highValue that catches up on the next layout, so zooming IN and writing the
        // offset at once truncates it. Written twice: now (right when content shrank) and on the next tick.

        /// <summary> Horizontal scroll that survives the content resize the same frame caused. </summary>
        private void SetHorizontalDeferred(float value)
        {
            SetHorizontal(value);

            _pendingContentAnchor = float.NaN;
            _pendingHorizontal = value;
            if (_hasPendingHorizontal) return;
            _hasPendingHorizontal = true;
            Root.schedule.Execute(ApplyPendingHorizontal);
        }

        // The anchor is deferred, never the scroller value: the zoom MOVES StartReservePx (the ruler
        // remeasures in the redraw the zoom schedules), so a number computed against the old reserve is
        // written over the new geometry. The CONTENT position the author zoomed at does not go stale.

        /// <summary> Deferred horizontal scroll expressed as "hold this content x at anchorX". </summary>
        private void SetHorizontalAnchorDeferred(float contentX, float anchorX)
        {
            SetHorizontal(FromContentX(contentX) - anchorX);

            _pendingContentAnchor = contentX;
            _pendingAnchorX = anchorX;
            if (_hasPendingHorizontal) return;
            _hasPendingHorizontal = true;
            Root.schedule.Execute(ApplyPendingHorizontal);
        }

        private void ApplyPendingHorizontal()
        {
            _hasPendingHorizontal = false;
            SetHorizontal(float.IsNaN(_pendingContentAnchor)
                ? _pendingHorizontal
                : FromContentX(_pendingContentAnchor) - _pendingAnchorX);
        }

        private float _pendingHorizontal;
        private float _pendingContentAnchor = float.NaN;
        private float _pendingAnchorX;
        private bool _hasPendingHorizontal;

        /// <summary> Vertical counterpart of SetHorizontalDeferred - same layout-lag problem, same
        /// fix: a lane range that just grew hasn't reached the scroller's highValue yet. </summary>
        private void SetVerticalDeferred(float value)
        {
            SetVertical(value);

            _pendingVertical = value;
            if (_hasPendingVertical) return;
            _hasPendingVertical = true;
            Root.schedule.Execute(ApplyPendingVertical);
        }

        private void ApplyPendingVertical()
        {
            _hasPendingVertical = false;
            SetVertical(_pendingVertical);
        }

        private float _pendingVertical;
        private bool _hasPendingVertical;

        private void UpdateContainers()
        {
            var size = ContentSize;
            var width = new StyleLength(size.x + StartReservePx + EndReservePx);
            var height = new StyleLength(size.y);

            // An absolutely-positioned child is laid out against its parent's PADDING box, so this
            // one line is what moves every layer, every label and every item together.
            var startPad = new StyleLength(StartReservePx);
            _container.style.paddingLeft = startPad;
            _containerHorizontal.style.paddingLeft = startPad;

            _container.style.width = width;
            _containerHorizontal.style.width = width;
            _container.style.height = height;
            _containerVertical.style.height = height;

            MarkDirty();
        }

        #region Drawers

        private readonly List<ITimelineDrawer> _drawers = new();
        private bool _redrawScheduled;
        private bool _redrawArrowOnly;
        private bool _redrawMissed;
        private IVisualElementScheduledItem _visibilityPoll;
        private bool _wasVisible;

        /// <summary> How often a timeline re-checks whether it is on screen - in both directions,
        /// see PollVisibility. Only walks the parent chain: no layout, no drawing. </summary>
        private const long HiddenRetryIntervalMs = 200;

        /// <summary> Registers a drawer: it initializes at once (creates and warms its pool), the first draw
        /// is on the next UI tick. Registration order is Draw order, lowest layers first. </summary>
        public void RegisterDrawer(ITimelineDrawer drawer)
        {
            _drawers.Add(drawer);
            drawer.Initialize(this);
            Disposables.AddTo(Disposables);
            MarkDirty();
        }

        /// <summary> Invalidates. Any number of calls within a frame collapse into ONE Redraw on the next
        /// tick. </summary>
        public void MarkDirty()
        {
            _redrawArrowOnly = false; // повышаем уже запланированную отрисовку маркера до полной
            if (_redrawScheduled) return;
            _redrawScheduled = true;
            Root.schedule.Execute(ExecuteScheduledRedraw);
        }

        // Why a separate path from MarkDirty: Timelines/CLAUDE.md, "Moving the playhead is MarkArrowDirty".

        /// <summary> Invalidates the time cursor ONLY. A MarkDirty arriving afterwards upgrades the
        /// scheduled pass to a full one, never the reverse. </summary>
        public void MarkArrowDirty()
        {
            if (_redrawScheduled) return; // полная (или такая же) отрисовка уже запланирована - она нарисует и маркер
            _redrawScheduled = true;
            _redrawArrowOnly = true;
            Root.schedule.Execute(ExecuteScheduledRedraw);
        }

        private void ExecuteScheduledRedraw()
        {
            var arrowOnly = _redrawArrowOnly;
            _redrawScheduled = false;
            _redrawArrowOnly = false;
            Redraw(arrowOnly);
        }

        // Hand-marked because it is the heaviest thing the editor does off an event: a Query over the
        // segment tree plus a pass over every drawer's pool, on a timeline that holds a clip per
        // object of the level. Every timeline shares this method, so one marker covers all six.
        private void Redraw(bool arrowOnly)
        {
            using var _ = Profile.TimelineRedraw();

            // A hidden subtree's layout is frozen and nothing tells an element an ancestor became visible
            // again (a restored identical layout fires no GeometryChangedEvent), hence the parent-chain poll
            // below.
            if (!Root.IsDisplayedInHierarchy())
            {
                _redrawMissed = true;
                return;
            }

            var viewportLayout = _view.contentViewport.layout;
            if (float.IsNaN(viewportLayout.width) || float.IsNaN(viewportLayout.height))
                return; // layout ещё не рассчитан - дождёмся GeometryChangedEvent

            // Долг полной отрисовки, накопленный в скрытом состоянии, старше любой отрисовки
            // маркера: та рисует подмножество, поэтому погасить им долг нельзя.
            if (_redrawMissed) arrowOnly = false;
            _redrawMissed = false;

            var context = new TimelineDrawContext(
                new float2(ToContentX(_view.horizontalScroller.value), _view.verticalScroller.value),
                new float2(viewportLayout.width, viewportLayout.height),
                ContentSize,
                _scale,
                LastFrame);

            RefreshTimeLabel();

            if (arrowOnly)
            {
                _timeArrow?.Draw(in context);
                return;
            }

            for (var i = 0; i < _drawers.Count; i++)
                _drawers[i].Draw(in context);
        }

        // A HIDDEN TIMELINE OWES A REBUILD INSTEAD OF DOING ONE: subclasses route AnyApplied through
        // RebuildOrDefer, PollVisibility repays the debt, outside callers start with EnsureDataFresh. A
        // visible view rebuilds synchronously, or it would reorder against the other AnyApplied listeners.

        /// <summary> Set while an AnyApplied rebuild is owed and not yet run. </summary>
        private bool _dataStale;

        /// <summary> What this view's AnyApplied rebuild does - run now by RebuildOrDefer, or later by
        /// EnsureDataFresh. Other triggers (load, selection, expansions) keep calling their rebuild
        /// directly. </summary>
        protected virtual void RebuildData()
        {
        }

        /// <summary> On screen = on a panel AND displayed all the way up. <c>IsDisplayedInHierarchy</c>
        /// alone answers true for a detached subtree. </summary>
        private bool IsOnScreen => Root.panel != null && Root.IsDisplayedInHierarchy();

        /// <summary> Rebuilds now when this view is on screen, else records that the data is stale. </summary>
        protected void RebuildOrDefer()
        {
            if (Root.panel == null || !Root.IsDisplayedInHierarchy())
            {
                _dataStale = true;
                return;
            }

            _dataStale = false;
            RebuildData();
        }

        /// <summary> Repays a deferred rebuild, if one is owed. Call before reading rebuilt data from
        /// a path that can run while the view is hidden. </summary>
        protected void EnsureDataFresh()
        {
            if (!_dataStale) return;

            _dataStale = false;
            RebuildData();
        }

        private void StartVisibilityPoll()
        {
            if (_visibilityPoll != null) return;
            _visibilityPoll = Root.schedule.Execute(PollVisibility).Every(HiddenRetryIntervalMs);
        }

        private void StopVisibilityPoll()
        {
            _visibilityPoll?.Pause();
            _visibilityPoll = null;
        }

        // Latches BOTH directions, so it runs unconditionally: hiding fires no event either, and a hidden
        // timeline keeps its rented elements. Waiting for a MarkDirty never ends with the editor paused.
        private void PollVisibility()
        {
            var visible = Root.IsDisplayedInHierarchy();
            if (visible == _wasVisible)
            {
                // A detached window re-attaches without this latch ever seeing it hidden, so an edit
                // deferred meanwhile is repaid here rather than only on the transition below.
                if (visible) EnsureDataFresh();
                return;
            }

            _wasVisible = visible;

            if (!visible)
            {
                for (var i = 0; i < _drawers.Count; i++)
                    _drawers[i].ReleaseAll();

                // Everything drawn is gone, so whatever is scheduled is no longer enough: the next
                // pass has to be a full one whether or not anything else marks this dirty.
                _redrawMissed = true;
                return;
            }

            // Data first, then the scroll, then the redraw: a pending reveal was captured against the
            // items as they were, and scrolling is what decides which items the redraw builds for.
            EnsureDataFresh();

            if (_hasPendingReveal)
            {
                _hasPendingReveal = false;
                ScrollIntoView(_pendingReveal);
            }

            if (!_redrawMissed) return;
            _redrawMissed = false;
            MarkDirty();
        }

        private void OnViewportGeometryChanged(GeometryChangedEvent e)
        {
            ReclampScale(); // the fit floor is a function of the viewport width
            SyncGutters();
            MarkDirty();
        }

        /// <summary> Keeps the ruler's and lane labels' ScrollViews as wide/tall as _view's real viewport: a
        /// Hidden scroller reserves zero layout space, so they would run a scrollbar over and drift out of
        /// alignment. Mirrors the reservation as padding measured off _view's own scrollers; self-corrects
        /// when they hide. </summary>
        private void SyncGutters()
        {
            var verticalGutter = _view.verticalScroller.resolvedStyle.display == DisplayStyle.Flex
                ? _view.verticalScroller.resolvedStyle.width
                : 0f;
            var horizontalGutter = _view.horizontalScroller.resolvedStyle.display == DisplayStyle.Flex
                ? _view.horizontalScroller.resolvedStyle.height
                : 0f;

            if (float.IsNaN(verticalGutter)) verticalGutter = 0f;
            if (float.IsNaN(horizontalGutter)) horizontalGutter = 0f;

            _viewHorizontal.style.paddingRight = verticalGutter;
            _viewVertical.style.paddingBottom = horizontalGutter;
        }

        /// <summary> Creates a stretched, pointer-transparent layer in the main container. Layers fix
        /// z-order by creation order (= drawer registration order), since pools add elements lazily and
        /// would land on top. Every main-container drawer must put its elements only in its own layer.
        /// </summary>
        public VisualElement CreateContentLayer(string layerName = null) => CreateLayer(_container, layerName);

        /// <summary> The same for _containerHorizontal (the ruler), so the arrow handle draws over frame
        /// labels. </summary>
        public VisualElement CreateHorizontalLayer(string layerName = null) =>
            CreateLayer(_containerHorizontal, layerName);

        /// <summary> То же самое, но для _containerVertical (панель дорожек). </summary>
        public VisualElement CreateVerticalLayer(string layerName = null) => CreateLayer(_containerVertical, layerName);

        private static VisualElement CreateLayer(VisualElement parent, string layerName)
        {
            var layer = new VisualElement
            {
                name = layerName,
                pickingMode = PickingMode.Ignore,
                style =
                {
                    position = new StyleEnum<Position>(Position.Absolute),
                    left = new StyleLength(0f),
                    top = new StyleLength(0f),
                    right = new StyleLength(0f),
                    bottom = new StyleLength(0f),
                }
            };

            parent.Add(layer);
            return layer;
        }

        #endregion

        #region TimelineTree API

        // Facade over TimelineSegmentTree. Items live in FRAMES and LANES, not pixels (StartX = frame, Width
        // = frames, Lane = track); drawers convert via their config, so zoom never rebuilds a huge index.

        public void AddTimelineItem(in TimelineItem item)
        {
            _timelineTree.Add(item);
            MarkDirty();
        }

        public void RemoveTimelineItem(int id)
        {
            _timelineTree.Remove(id);
            MarkDirty();
        }

        public void QueryTimeline(in TimelineViewport viewport, NativeList<int> results)
            => _timelineTree.Query(viewport, results);

        /// <summary> Empties the spatial index, keeping the memory it already holds. </summary>
        public void ClearTimeline()
        {
            _timelineTree.Clear();
            MarkDirty();
        }

        // Every timeline rebuilds after each applied op and holds its own `_items`, so the index is REPLACED
        // FROM IT in one pass (why not an insert per item: TimelineSegmentTree.Build).

        /// <summary> Replaces the whole spatial index with these items. </summary>
        protected void RebuildTimeline(ICollection<TimelineItem> items)
        {
            _rebuildBuffer.Clear();
            if (_rebuildBuffer.Capacity < items.Count) _rebuildBuffer.Capacity = items.Count;
            foreach (var item in items) _rebuildBuffer.Add(item);

            _timelineTree.Build(_rebuildBuffer); // sorts the buffer in place
            MarkDirty();
        }

        #endregion

        #region Content (используется пулами отрисовщиков: добавление — один раз, дальше только translate)

        public void AddContent(VisualElement element, float2 position)
        {
            element.style.position = new StyleEnum<Position>(Position.Absolute);
            var translate = new Translate(new Length(position.x), new Length(position.y));
            element.style.translate = new StyleTranslate(translate);
            _container.Add(element);
        }

        public void AddContentHorizontal(VisualElement element, float position)
        {
            element.style.position = new StyleEnum<Position>(Position.Absolute);
            var translate = new Translate(new Length(position), new Length(0f));
            element.style.translate = new StyleTranslate(translate);
            _containerHorizontal.Add(element);
        }

        public void AddContentVertical(VisualElement element, float position)
        {
            element.style.position = new StyleEnum<Position>(Position.Absolute);
            var translate = new Translate(new Length(0f), new Length(position));
            element.style.translate = new StyleTranslate(translate);
            _containerVertical.Add(element);
        }

        public void EditContent(VisualElement element, float2 position)
        {
            var translate = new Translate(new Length(position.x), new Length(position.y));
            element.style.translate = new StyleTranslate(translate);
        }

        public void EditContentHorizontal(VisualElement element, float position)
        {
            var translate = new Translate(new Length(position), new Length(0f));
            element.style.translate = new StyleTranslate(translate);
        }

        public void EditContentVertical(VisualElement element, float position)
        {
            var translate = new Translate(new Length(0f), new Length(position));
            element.style.translate = new StyleTranslate(translate);
        }

        public void RemoveContent(VisualElement element, float2 position)
        {
            _container.Remove(element);
        }

        public void RemoveContentHorizontal(VisualElement element, float position)
        {
            _containerHorizontal.Remove(element);
        }

        public void RemoveContentVertical(VisualElement element, float position)
        {
            _containerVertical.Remove(element);
        }

        #endregion

        /// <summary> Лимиты и чувствительность управления таймлайном колесом мыши (ctrl+wheel / shift+wheel). </summary>
        [Serializable]
        public struct Config
        {
            /// <summary> ABSOLUTE floor for Scale. The floor actually enforced is the one at which
            /// the whole timeline fits the viewport - see BaseTimelineView.ResolveMinScale. </summary>
            public float minScale;

            /// <summary> Максимальный Scale. </summary>
            public float maxScale;

            /// <summary> Scale a timeline opens at, and the one its Reset button returns to. Well
            /// under 1 on purpose: at pixelsPerFrame it is FRAMES that are counted, so a scale near
            /// 1 opens the view on a fraction of a second and shows nothing an author can place
            /// content against - the opening view has to be a stretch of the SONG. </summary>
            public float defaultScale;

            /// <summary> Мультипликативная чувствительность зума на единицу WheelEvent.delta.y (shift+wheel). </summary>
            public float zoomWheelSensitivity;

            /// <summary> Чувствительность горизонтального пана в px на единицу WheelEvent.delta.y (ctrl+wheel). </summary>
            public float panWheelSensitivity;

            /// <summary> Width of one frame in pixels at Scale = 1. </summary>
            public float pixelsPerFrame;

            /// <summary> Height of one lane in pixels. Never scaled - see BaseTimelineView.ContentSize. </summary>
            public float laneHeight;

            /// <summary> Floor of the lane range shown even when no object uses a layer this low; the range
            /// still expands to fit real data (LevelTimelineView.RebuildFromLevelState). </summary>
            public int defaultMinLane;

            /// <summary> === (new) === Same as defaultMinLane, but the ceiling. </summary>
            public int defaultMaxLane;

            /// <summary> Seconds the "focus marker" button must be held before it starts
            /// continuously re-centering the view on the time arrow every frame (see
            /// BaseTimelineView.OnFocusMarkerPointerDown) - a tap shorter than this just runs the
            /// existing single Focus() via its ClickEvent handler. </summary>
            public float focusMarkerHoldDelay;

            public Config(float minScale, float maxScale, float defaultScale,
                float zoomWheelSensitivity, float panWheelSensitivity,
                float pixelsPerFrame, float laneHeight)
            {
                this.minScale = minScale;
                this.maxScale = maxScale;
                this.defaultScale = defaultScale;
                this.zoomWheelSensitivity = zoomWheelSensitivity;
                this.panWheelSensitivity = panWheelSensitivity;
                this.pixelsPerFrame = pixelsPerFrame;
                this.laneHeight = laneHeight;
                defaultMinLane = -10;
                defaultMaxLane = 10;
                focusMarkerHoldDelay = 0.5f;
            }

            public static Config Default => new()
            {
                minScale = 0.001f,
                maxScale = 16f,
                defaultScale = 0.04f,
                zoomWheelSensitivity = 0.01f,
                panWheelSensitivity = 10f,
                pixelsPerFrame = 20f,
                laneHeight = 24f,
                defaultMinLane = -10,
                defaultMaxLane = 10,
                focusMarkerHoldDelay = 0.5f,
            };
        }
    }
}