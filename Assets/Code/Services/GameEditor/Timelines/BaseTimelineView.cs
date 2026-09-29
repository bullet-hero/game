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

        // The frame readout doubles as the "go to the playhead" control the toolbar used to carry as
        // its own button: a number is the one thing on this timeline that already MEANS the
        // playhead, so pressing it to jump there needs no icon to explain it, and the button's whole
        // width goes back to the timeline.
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

            // A TAB CARRIES ONLY THE TOOLS IT CAN HONOUR, and the rest are absent ENTIRELY: the
            // points timeline has no span to resize and nothing to cut in half, and the Prefab one
            // highlights a single object, so a box has no result to report there. That is what makes
            // Local's row two buttons (Selection and Marquee - a radio group of one explained
            // nothing, which is why it used to carry none) and Prefab's three. Every lookup below is
            // therefore null-checked: which buttons a tab carries is authored in UXML and must not be
            // able to take the whole timeline down with it.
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
            // A WHEEL NOTCH IS A FIXED NUMBER OF PIXELS AND A LANE IS NOT, so the timelines with the
            // shortest lanes travel further per notch measured in ROWS than any other - the gesture
            // that steps a few rows on the Level tab runs past a whole track group on Events.
            // WheelScrollScale is what those narrow, and it MULTIPLIES UI Toolkit's own default
            // rather than replacing it, so one notch stays whatever the engine says it is.
            //
            // Here rather than in the constructor, and that is not tidiness: the property is virtual,
            // and a base constructor reading one runs against a subclass whose own fields are still
            // unassigned.
            _view.mouseWheelScrollSize *= WheelScrollScale;

            // The pinch is tracked in TRICKLE-DOWN, one phase above everything the timeline draws
            // inside itself, and that is what makes it work over content at all: a clip's own drag
            // calls StopPropagation on pointer-down (TimelineItemsDrawer.OnItemPointerDown), so a
            // finger resting on a clip never reached a bubble-phase handler here - a two-finger zoom
            // that started over a clip simply never began, and the drag it did start ended as a click.
            // Panning stays on the bubble phase, where that same StopPropagation is exactly what keeps
            // a clip drag from also panning the view underneath it.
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

            _viewVertical.SubscribeCallback<PointerDownEvent>(ViewVertical_OnDownEvent).AddTo(Disposables);
            _viewVertical.SubscribeCallback<PointerMoveEvent>(ViewVertical_OnMoveEvent).AddTo(Disposables);
            _viewVertical.SubscribeCallback<PointerUpEvent>(ViewVertical_OnUpEvent).AddTo(Disposables);

            _view.horizontalScroller.SubscribeValueChanged(View_OnScrollerHorizontal).AddTo(Disposables);
            _view.verticalScroller.SubscribeValueChanged(View_OnScrollerVertical).AddTo(Disposables);
            _viewHorizontal.horizontalScroller.SubscribeValueChanged(ViewHorizontal_OnScrollerHorizontal)
                .AddTo(Disposables);
            _viewVertical.verticalScroller.SubscribeValueChanged(ViewVertical_OnScrollerVertical).AddTo(Disposables);

            // TrickleDown, and that is load-bearing. ScrollView registers its own wheel handler on
            // its contentViewport - a DESCENDANT of the ScrollView we subscribe to - so on the
            // bubble-up phase the built-in scroll has already happened by the time we get the
            // event, and StopPropagation lands too late to undo it. Trickling down puts us above
            // contentViewport in the propagation order, which is the only place a modifier chord
            // can claim the wheel outright.
            _view.SubscribeCallback<WheelEvent>(View_OnWheelEvent, TrickleDown.TrickleDown).AddTo(Disposables);
            _viewHorizontal.SubscribeCallback<WheelEvent>(ViewHorizontal_OnWheelEvent, TrickleDown.TrickleDown)
                .AddTo(Disposables);
            _viewVertical.SubscribeCallback<WheelEvent>(ViewVertical_OnWheelEvent, TrickleDown.TrickleDown)
                .AddTo(Disposables);

            _view.contentViewport.SubscribeCallback<GeometryChangedEvent>(OnViewportGeometryChanged).AddTo(Disposables);

            // The frame readout is a plain Label in a plain container, not a Button, so there is no
            // Clickable behind it and no ClickEvent to subscribe to - the tap is resolved from the
            // pointer pair itself. Capturing is what guarantees the up half arrives even if the
            // finger drifts off the 125px box mid-hold.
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

        /// <summary>
        /// Разрешённый клик (PointerDown+PointerUp примерно в одной точке, без драга) в одной
        /// из трёх скролл-областей таймлайна. ContentPosition уже в CONTENT-пиксельном
        /// пространстве (смещение скроллера + локальная позиция) - том же, что использует
        /// TimelineDrawContext.ViewportPosition - поэтому дровер конвертирует её в свои
        /// доменные единицы (кадры/лейны) тем же кодом, что и во время Draw, без лишней
        /// бухгалтерии на своей стороне.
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

        // A gesture belongs to ONE pointer, and the area alone could not say so: a second finger
        // tapping the same scroll view ended the first one's gesture on ITS release, comparing ITS
        // position against the first finger's start - which on the horizontal ruler (where no pinch
        // is tracked at all) raised a scrub-click the author never made, and left the finger that was
        // actually scrubbing dead for the rest of the press.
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
                RaiseHorizontalScrub(_startPosition);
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

        /// <summary>
        /// Content-pixel position (same space as TimelineClickEvent.ContentPosition, Main area only)
        /// of the press that opened the menu currently being acted on - so an item can create
        /// something exactly where the author pressed, however far the timeline scrolled while the
        /// menu was up. BaseTimelineView itself doesn't know pixelsPerFrame/laneHeight (that's
        /// TimelineItemsDrawer.Config, per concrete view), so concrete views convert this into a
        /// frame/lane themselves via TimelineItemsDrawer.TryContentToFrameLane.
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

        // A timeline's menu belongs to EMPTY SPACE only, and a press landing on a clip or a keyframe
        // opens nothing at all. Items here are drag targets first - moved, trimmed, slipped, cut -
        // so a menu competing for the same press competes with the gesture the author actually came
        // for. Whatever an item's menu would have offered is reachable from the inspector, the
        // toolbar or a shortcut, none of which are in the way of a drag.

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

        // THE "+" IS THE TAB'S OWN, and the right-click menu is not a substitute for it. A timeline
        // creates at the position that was pressed, which is exactly why it cannot be found: nothing
        // on screen says a press on empty space offers anything, and the Audio tab - the one with no
        // menu at all - could only be filled from a button three panels away. The "+" answers
        // "create something here" without a position, so it always creates at the playhead.
        //
        // Which tabs carry one is authored in UXML (Level/Audio/Prefab); a tab whose row has no
        // "timeline-add" never reaches this at all.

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

            // Anchored at the button's TOP edge, unlike the toolbar's own add menu
            // (EditorView.OnAddObject), which uses the bottom one. This row sits at the bottom of the
            // screen, so the menu always flips above the anchor (AnchoredPopupLayoutMath) - and
            // flipping from the bottom edge would land the menu ON the button, leaving the pointer
            // over its last row and one twitch from invoking it.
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

        // Panel space, not e.localPosition: the two fingers land on whatever content element is
        // under each of them, so two localPositions are measured against two different origins -
        // their distance is then meaningless. Panel coordinates share one origin by construction,
        // and are also what the zoom anchor needs (it converts into the viewport itself).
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

            // ...and everything a finger had already grabbed INSIDE the view. A pinch commits
            // nothing: without this, a zoom begun with one finger resting on a clip reselected that
            // clip when the finger left - or, in Scissors mode, CUT it - because the drag never moved
            // and therefore still read as a click.
            CancelPointerGestures();

            // Both fingers are captured, and that is what keeps the pinch from getting stuck: an
            // uncaptured finger lifted outside the timeline sends its up to whatever is under it
            // instead, this dictionary keeps that entry forever, and from then on every single-finger
            // pan and tap is suppressed by a pinch that is not happening.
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

            // The survivor of a two-finger zoom goes on panning from wherever it now stands, rather
            // than doing nothing until it is lifted too - the same handover the viewport does
            // (EditorInputCameraView's UpdateStart). _gesturePinched is what keeps its own release
            // from then reading as a tap, since restarting here zeroes the travel a click is measured
            // by. Only the main area pans this way; the two scrollbars track no pinch at all.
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
                // NEGATED: wheel UP moves the timeline FORWARD in time. WheelEvent.delta.y is
                // positive when the wheel turns towards the author, so adding it drove the playhead
                // BACK on a push and forward on a pull - the opposite of every other surface here,
                // where a push moves the content away from you. One sign, every horizontal timeline,
                // since all six share this handler.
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

        // Guards against a feedback loop: _viewHorizontal/_viewVertical are hidden-scrollbar
        // ScrollViews whose own [lowValue, highValue] range isn't guaranteed to match _view's
        // exactly (see SyncGutters - _viewVertical gets an extra paddingBottom reservation _view
        // doesn't have, shifting its effective viewport height). Assigning the SAME raw value to
        // both can get silently re-clamped by the side view's own (slightly different) range,
        // which fires its valueChanged callback (View{Horizontal,Vertical}_OnScroller*) right back
        // into SetHorizontal/SetVertical with that re-clamped value - corrupting _view's own,
        // correctly-clamped value with it. Reproduced specifically by dragging THROUGH the
        // vertical-only view (its own valueChanged round-trips into _view's scroller). One flag per
        // axis so a diagonal drag (both axes updating in the same OnMove) doesn't block itself.
        private bool _updatingHorizontal;
        private bool _updatingVertical;

        // THE MAIN VIEW CLAMPS AND THE SIDE VIEW COPIES WHAT CAME OUT, never the value that went in.
        // The three ScrollViews are meant to share one offset, but they do not share one RANGE: a
        // scroller's high value is its content minus its own viewport, and the main view's viewport
        // is narrower by whatever its visible vertical scrollbar takes (taller by its horizontal
        // one). SyncGutters mirrors that reservation with padding and gets the two close, but
        // "close" is not the same number - so scrolling to the far end wrote a value the main view
        // clamped and the ruler did not, and the ruler stood a scrollbar's width further right than
        // the content it labels. Reading the scroller back makes the main view the only thing that
        // decides where the end is, whatever either range says.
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

        // Отдельная ссылка на маркер, НЕ связанная с RegisterDrawer/порядком слоёв - тот
        // по-прежнему отвечает только за z-порядок отрисовки. Эта ссылка нужна ТОЛЬКО для
        // того, чтобы Focus() мог перевести кадр в пиксели (через PixelsPerFrame маркера)
        // и чтобы кнопка "камера" знала, на какой именно кадр наводиться (CurrentFrame).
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

        // The label mirrors the playhead, so it is driven off the same redraw MarkArrowDirty
        // schedules rather than off TimeArrowDrawer.CurrentFrameChanged: that one is the USER-edit
        // channel and deliberately stays silent for SetFrameWithoutNotify, which is the playback
        // path - subscribing to it would freeze the number exactly while the level is running. The
        // mirror never writes back; see the CLAUDE.md note on the 11-15% clock drift that
        // reporting a mirrored playhead as an edit once caused.

        /// <summary> Writes the playhead's frame into "timeline-time-label", if this timeline has
        /// both. A timeline with no playhead of its own (the Prefab one) shows an em dash. </summary>
        private void RefreshTimeLabel()
        {
            if (_timeLabel == null) return;

            var frame = _timeArrow?.CurrentFrame ?? FrameRules.NoFrame;
            // The written flag is what makes the FIRST write happen at all - the label's authored
            // text and the arrow's starting frame usually already agree, and a plain equality guard
            // would then leave a Prefab timeline (which has no arrow) showing the authored text
            // forever.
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

        /// <summary>
        /// Shows/hides everything around the timeline that is NOT inside its body - the button row,
        /// and whatever else a concrete view passes in (the Prefab breadcrumb). Those used to live
        /// inside the body and hid with it; they are siblings now, so a view swapping the body for
        /// a placeholder has to hide them explicitly or they float over the placeholder.
        /// </summary>
        protected void SetChromeVisible(bool visible, params VisualElement[] extra)
        {
            var display = visible ? DisplayStyle.Flex : DisplayStyle.None;

            // THE HINT IS THE ONE THING THAT OUTLIVES HIDDEN CHROME. A timeline hides its tools when
            // it has nothing to work on and shows a placeholder instead - which is precisely the
            // moment someone needs to be told what this timeline is and how to get content onto it.
            // So the strip itself stays, and every child of it hides EXCEPT the hint.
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

        /// <summary>
        /// Прокручивает главный вьюпорт так, чтобы указанный кадр оказался в его центре.
        /// Требует зарегистрированного через SetTimeArrow маркера (для конверсии кадр -> пиксели
        /// через его PixelsPerFrame) - без него это no-op.
        /// </summary>
        public void Focus(int frame)
        {
            if (_timeArrow == null) return;

            var contentX = FromContentX((frame + ContentOffsetFrames) * _timeArrow.PixelsPerFrame * _scale);
            var viewportWidth = _view.contentViewport.layout.width;
            if (float.IsNaN(viewportWidth)) viewportWidth = 0f; // layout ещё не посчитан - прижмёмся к левому краю

            SetHorizontal(contentX - viewportWidth * 0.5f);
        }

        /// <summary>
        /// Scrolls the main viewport so the given lane is vertically centered (the lane's own
        /// middle, not its top edge) - the vertical counterpart to Focus(frame). Doesn't need a
        /// TimeArrow (a lane isn't tied to the time cursor), only ConfigData.laneHeight.
        /// </summary>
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

        /// <summary>
        /// Holding the frame readout (instead of a plain click/tap) keeps the view centered on the
        /// arrow every frame - e.g. scrubbing/playing while held keeps the playhead in view
        /// without repeated clicking. StartingIn(delay) means the FIRST FollowMarker call only
        /// fires after ConfigData.focusMarkerHoldDelay - a short tap never engages this at all,
        /// it just centres once when the pointer comes back up.
        /// Every(1) then repeats as fast as the panel itself updates (effectively every frame)
        /// until StopFocusMarkerFollow pauses it.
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

        // DRAGGING PAST THE EDGE MOVES THE VIEW, and the ticker lives here rather than in the
        // gesture that needs it because the SCROLL does: SetHorizontal/SetVertical are this
        // view's, they clamp against this view's own ranges, and two gestures (a clip drag,
        // owned by TimelineItemsDrawer, and a selection box, owned by this view) need the same
        // behaviour out of them. Each hands over its own REFRESH instead, since only the
        // gesture knows what has to be recomputed once the content has moved under the
        // pointer - and something must, or the dragged clip stays where it was drawn while the
        // view slides away from it.
        //
        // The pointer is remembered in WORLD space and converted per tick: a viewport-local
        // position would be correct on the frame it was taken and wrong on the next one, the
        // viewport being exactly the thing that is moving.
        //
        // Scheduled on Root for StartFocusMarkerFollow's reason - a scheduled item on a hidden
        // element stops ticking, and the body a placeholder swaps out is hidden.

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

        // ZOOM AND SCROLL, which is what the button's own tooltip has always promised ("zoom and
        // scroll back to the whole timeline") and what it did not do: it moved the scale and left
        // the view wherever it was, so a reset pressed after scrolling to the end of a long level
        // showed the far end at the default zoom rather than the beginning.
        //
        // It reaches THIS timeline and no other, by construction rather than by a guard - the
        // scale is a field of this view and the scroll lives in this tab's own three ScrollViews.
        // Deferred, because the scroller's range has not caught up with the new scale on the frame
        // it is written (the same layout lag SetHorizontalDeferred exists for).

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

        // HOW MUCH OF A CLIP COUNTS AS REVEALED, and it is a width for TEXT rather than a number of
        // frames: the label slides to the left edge of whatever is visible, so what decides whether
        // a selection is readable is how many PIXELS of the clip that leaves it, at any zoom. Four
        // times TimelineItemsDrawer's own MinLabelWidthPx, which is the width below which it stops
        // drawing the label at all - that one is "is a label worth a text mesh", this one is "can a
        // name be read". An item narrower than this is revealed whole instead (see
        // TimelineItemGeometry.TryResolveRevealScrollX), which is every point item.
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

        // A KeyDownEvent goes to whatever holds UI Toolkit FOCUS, and nothing in a timeline is
        // focusable on its own: the clips are pooled elements, and a collection view here does not
        // take focus from a click either (the raw editor's tree makes its own rows focusable for
        // exactly this reason - see RawView.MakeRow). So the BODY is made focusable and a press
        // inside it lands focus there, which is also what decides ownership: the surface the author
        // last clicked owns the arrows, and the hierarchy keeps its own while it is the focused one.
        //
        // The handler sits on Root rather than on the scroll view, so a press works from wherever
        // focus landed inside this tab, and in the capture phase so nothing swallows it first - the
        // same wiring RawView and FrameHierarchyView carry.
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

        // The BODY rather than Root, and that is the whole guard: whether an unselected Tab hides
        // itself or only its content container is UI Toolkit's business, and the scroll view is
        // inside both. It also answers correctly for the two timelines that swap their body for a
        // placeholder (Local, Prefab) - with nothing bound there is nothing to navigate either.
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

        // A selection made on another surface has to be brought into view HERE too (see
        // SelectionRevealService), and this timeline is very often not the tab on screen when that
        // happens - a hidden subtree's layout is frozen, so its viewport size reads as NaN and any
        // scroll computed from it would be nonsense. The request is therefore remembered and carried
        // out when the tab comes back, which is also what makes switching to it show the object
        // already in view instead of wherever it was left.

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

        // HORIZONTALLY THIS REVEALS A READABLE EDGE RATHER THAN THE ITEM'S START, and the reason is
        // in TimelineItemGeometry's own header: an object longer than the viewport used to send the
        // author to its first frame, away from the part of the level they were reading, to show them
        // a name that slides into view from a fraction of the clip anyway. Vertically it is still
        // "bring the lane inside": a lane is one row tall, so there is no partial-visibility case to
        // be clever about.

        /// <summary>
        /// Scrolls the main viewport by the least it takes to make an item readable - enough of it
        /// horizontally for its name, the whole lane vertically - and not at all while it already
        /// is, unlike Focus/FocusLane, which always centre. One arrow press moves one item, and
        /// re-centring on each would drag the whole timeline out from under the author while they
        /// step through neighbours they can already see.
        /// </summary>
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

        // THE ONLY GESTURE HERE THAT READS THE SEGMENT TREE WITHOUT DRAWING ANYTHING FROM IT. It
        // lives on the bubble phase alongside the pan it replaces rather than in TrickleDown beside
        // the pinch, and what makes that possible is the items drawer standing down: with the
        // Marquee tool active its OnItemPointerDown returns before capturing the pointer, so a box
        // started on top of a clip still reaches this view. Registering a second TrickleDown
        // listener instead would mean two gesture state machines racing over one press.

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

        // The press is a LADDER rather than one action: the first Escape drops a box being drawn,
        // the second clears what earlier boxes collected. SubscribeCancel (not ...Window) appends to
        // a list and consumes nothing, so every other Escape handler still runs, and the
        // focused-text-field guard is inside the service.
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

            // The beat grid's own pair, deliberately separate from the magnet above: that one lines
            // content up with other CONTENT, this one with the MUSIC, and one button meaning both
            // would let the nearer of two unrelated answers win a drag. Both are null on a tab that
            // carries neither, same as every other lookup here.
            if (_toolBeatSnap != null)
            {
                _toolBeatSnap.SetCheckedPseudoState(_toolMode.BeatSnapEnabled);
                _toolBeatSnap.SubscribeCallback<ClickEvent>(_ => _toolMode.ToggleBeatSnap()).AddTo(Disposables);
                _toolMode.OnBeatSnapChanged.Subscribe(_toolBeatSnap.SetCheckedPseudoState).AddTo(Disposables);
            }

            // The toggle changes what the grid CATCHES, not what it looks like - but a view still
            // gets told, since one of them (Local) has to re-collect what it draws in its own space.
            _toolMode.OnBeatSnapChanged.Subscribe(_ => OnBeatGridChanged()).AddTo(Disposables);

            // The three-rung fold button, which is ONE write plus a Clear rather than one per
            // object - see HierarchyExpansion on why the state is a mode plus its exceptions.
            // Both halves are null on a timeline that folds nothing: the button is absent from
            // its UXML and Expansions answers null.
            if (_toolExpansionCycle != null && Expansions != null)
            {
                RefreshExpansionButton();
                _toolExpansionCycle.SubscribeCallback<ClickEvent>(_ => OnExpansionCycleClicked())
                    .AddTo(Disposables);
                // Pushed as well as written, since the mode also moves when the OTHER surface
                // presses its own fold button and the two are synced - and when the author edits
                // the partial mask in the settings screen, which moves no mode at all but does
                // change what this timeline draws.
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

        // LEAVING THE BOX DOES NOT CLEAR WHAT IT CAUGHT any more, and the removal is the point
        // rather than a simplification: a box selects, and the obvious next gesture is to act on
        // what it caught with another tool. The clearing ladder is two rungs now - a click on
        // empty space and Escape - which are the two that are ASKED for. A `_wasMarqueeTool`
        // latch and an IsDisplayedInHierarchy guard existed only to keep the third rung from
        // reaching every timeline at once, and went with it.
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

        // WHICH INSTANCE THIS TIMELINE FOLDS BY, asked once instead of at four call sites.
        // ExpansionService.Timeline resolves the scope off GameData.ActivePrefabId ON READ,
        // which is right for a timeline whose CONTENT follows the active scope - the Prefab
        // one - and wrong for the LEVEL timeline, which goes on drawing Level.Game while a
        // template is open and therefore has to fold by the level's own state whatever scope
        // is active. That view overrides this; nothing else needs to.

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

        /// <summary>
        /// Frames a drag on this timeline may snap onto. The base contributes the playhead (when
        /// this timeline has one) and the scope's own two bounds; concrete views add clip edges and
        /// markers. Rebuilt once per gesture, never per pointer-move.
        /// </summary>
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

        // WHAT THE AUTHOR ASKED FOR, kept beside what the floor currently allows. The enforced
        // minimum is "the whole timeline fits the viewport", so it MOVES whenever the content
        // does - and the Local timeline collapses its content to one frame every time it is
        // unbound (ClearBoundTracks). Re-clamping _scale itself meant that collapse pinned the
        // zoom at maxScale and binding the next object only brought it back down to the new
        // FLOOR, never to the number the author had set: the zoom "reset on its own" every time
        // the selection was cleared. Re-clamping the REQUEST instead makes a temporary collapse
        // lossless, and costs one float.
        private float _requestedScale;

        public float2 SizeDelta => _sizeDelta;

        // The zoom is HORIZONTAL ONLY, and that is a decision, not an omission. Scaling the lanes
        // too meant zooming out to see a whole level also shrank every lane label out of
        // legibility - the axis carrying the object's layer/track name has nothing to gain from a
        // zoom whose subject is time. So Scale multiplies X and X alone; laneHeight is what a lane
        // measures at any zoom, and every drawer reads it raw (no `* Scale` anywhere on Y).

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

        /// <summary>
        /// Extra scrollable frames reserved BEFORE the timeline's first frame - grid lines/labels/
        /// the time-arrow handle are drawn into this space same as the (pre-existing, per-view)
        /// padding after the last real frame, but nothing can actually be added there (concrete
        /// views still clamp their own click-to-add frame math to [FrameRules.MinFrame, ...]).
        /// Exists so a point/handle centered exactly ON the first frame isn't half-clipped by the
        /// ScrollView's own left edge, and so "fit all frames" zoom doesn't need a sliver of
        /// horizontal scrollbar just to reveal that overhang.
        /// </summary>
        public int StartPadFrames { get; private set; }

        // THE PAD IS NOT THE WHOLE CONVERSION, and keeping the two apart is what stopped the origin
        // move from touching a dozen formulas. Content-local pixel space starts at the padded region
        // and real frame space starts at FrameRules.MinFrame, so what a frame->pixel conversion adds
        // is the DIFFERENCE - the pad minus the origin - not the pad on its own. Every drawer and
        // every hit test reads this one rather than StartPadFrames; the pad itself is only ever the
        // author-facing "how much slack is reserved" number.

        /// <summary> What every frame-&gt;pixel conversion adds and every pixel-&gt;frame conversion
        /// subtracts: the reserved pad, measured from the timeline's own first frame. </summary>
        public int ContentOffsetFrames => StartPadFrames - FrameRules.MinFrame;

        /// <summary> How many frames the timeline itself holds - neither pad included. </summary>
        public int FrameCount { get; private set; } = FrameRules.MinFrameDuration;

        /// <summary> The timeline's own last frame, which is what a ruler may label. </summary>
        public int LastFrame => FrameRules.LastFrameOf(FrameCount);

        // RESERVED IN PIXELS BECAUSE A LABEL IS MEASURED IN PIXELS. Both pads above are frames, and
        // a frame shrinks with the zoom while a label does not - so no number of padding frames
        // keeps the first and last labels whole at every zoom. The ruler asks for exactly the room
        // its own two overhangs need, once per redraw; what it asks for depends on the step and the
        // frame width and never on this, so there is no loop to settle.
        //
        // The START reserve moves the drawing, not just the scroll range: it is applied as padding
        // on the two content containers, so every absolutely-positioned layer inside them shifts
        // with it and no drawer needs to know it exists. What DOES need to know is the inverse -
        // every conversion from a scroller offset back into content space - which is why
        // ToContentX/FromContentX are the only sanctioned crossings.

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

        /// <summary>
        /// === (new, real-data lanes) === Sets the vertical range shown by the timeline in
        /// terms of an ACTUAL [minLane, maxLane) range rather than a 0-based count. Unlike
        /// frame count, lanes now map 1:1 to the level's object Layer values, which can be
        /// negative (see ValueRules.MinLayer/MaxLayer, roughly [-1000, 1000]) - content
        /// height and every lane&lt;-&gt;pixel conversion in the drawers (TimelineItemsDrawer,
        /// LaneTextDrawer) is relative to MinLane, NOT to 0. SetSizeVertical/SetSize(int2)
        /// below are kept for callers that genuinely want simple 0-based lane counts (e.g.
        /// FillTestData) - don't mix the two on the same view.
        /// </summary>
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

        // Zooming out past "the whole timeline fits" shows nothing but empty space to either side of
        // a level that is already fully on screen, and a FIXED floor cannot express that: at 20px a
        // frame, a 10k-frame level needs ~0.006 to fit and a 200-frame one needs ~0.3, so one number
        // either strands the long level permanently un-surveyable or lets the short one shrink into
        // a sliver. So the floor is the fit itself, recomputed from the content and the viewport;
        // ConfigData.minScale survives as the ABSOLUTE floor, guarding the degenerate cases (no
        // layout yet, no content) and nothing else.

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

        // Zooming about the viewport's left edge (which is what a bare SetScale does) makes the
        // content slide out from under the cursor, so a zoom aimed at one bar walks away from it.
        // Content pixels scale linearly with Scale, so the frame under the anchor is held by
        // scaling the scroll offset by the same ratio - no frame math, no PixelsPerFrame.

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

        // A Scroller clamps to its highValue, and that highValue only catches up with the widened
        // content on the next layout pass - so zooming IN and writing the offset in the same call
        // silently truncates it to the OLD maximum. Written twice on purpose: once now (correct
        // whenever the content shrank) and once on the following tick, by when the layout ran.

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

        // A ZOOM DEFERS THE ANCHOR, NEVER THE SCROLLER VALUE, and that is the whole of why there
        // are two of these. Translating between content pixels and the scroller reads
        // StartReservePx - and the zoom itself MOVES that reserve: the ruler remeasures its widest
        // label during the redraw the same zoom schedules (FrameTextDrawer.ReserveEdges ->
        // SetEdgeReservePx -> UpdateContainers rewrites the containers' padding). The redraw is
        // queued before this replay, so a number computed against the old reserve was written back
        // over the new geometry one tick later: the view rendered one correct frame at the new
        // scale and then jumped. What does not go stale is the CONTENT position the author zoomed
        // at, so that is what is kept and converted at the moment of the write.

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

        /// <summary>
        /// Регистрирует отрисовщик. Инициализация происходит сразу (drawer создаёт
        /// и прогревает свой пул), первая отрисовка - на ближайшем тике UI.
        /// Порядок регистрации = порядок вызова Draw (нижние слои регистрируй первыми).
        /// </summary>
        public void RegisterDrawer(ITimelineDrawer drawer)
        {
            _drawers.Add(drawer);
            drawer.Initialize(this);
            Disposables.AddTo(Disposables);
            MarkDirty();
        }

        /// <summary>
        /// Инвалидация. Любое число вызовов в пределах одного кадра схлопывается
        /// в ОДИН Redraw на ближайшем тике планировщика UI Toolkit - драг мыши,
        /// колесо и программный скролл могут дёргать это сколько угодно раз.
        /// </summary>
        public void MarkDirty()
        {
            _redrawArrowOnly = false; // повышаем уже запланированную отрисовку маркера до полной
            if (_redrawScheduled) return;
            _redrawScheduled = true;
            Root.schedule.Execute(ExecuteScheduledRedraw);
        }

        // Отделено от MarkDirty не ради микрооптимизации: курсор двигается на КАЖДОМ изменении
        // кадра (драг маркера, проигрывание), а полный Redraw - это Query по дереву отрезков плюс
        // проход пулов ВСЕХ дроверов, включая перевод элементов в display:none/flex, который
        // инвалидирует layout всей таймлайны. Ни один дровер, кроме самого маркера, от текущего
        // кадра не зависит, поэтому такая перерисовка была чистой потерей.

        /// <summary>
        /// Инвалидация ТОЛЬКО курсора времени. Схлопывается с полной инвалидацией так же, как
        /// MarkDirty схлопывается сама с собой: пришедший следом MarkDirty повышает запланированную
        /// отрисовку до полной, обратное повышение невозможно.
        /// </summary>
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

            // A collapsed panel / unselected tab keeps ticking this view's scheduled items, and a
            // hidden subtree's own layout values stay frozen at whatever they were - so the work
            // would be done against stale geometry and thrown away. Nothing tells a VisualElement
            // "an ancestor became visible again", hence the cheap parent-chain poll below rather
            // than a GeometryChangedEvent (which does not fire when the restored layout matches
            // the frozen one).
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

        // A HIDDEN TIMELINE DOES NOT REBUILD ON AN EDIT, IT OWES ONE. Every AnyApplied used to rebuild
        // all six timelines' data synchronously whether or not they were on screen - only the DRAW was
        // skipped (Redraw's own check) - and on a large level that rebuild is several full passes over
        // it. A subclass routes its AnyApplied rebuild through RebuildOrDefer instead; while the view
        // is hidden or detached that only records the debt, and PollVisibility repays it once, before
        // anything is drawn or revealed. Anything an OUTSIDE caller may reach while the view is hidden
        // and that reads the rebuilt data starts with EnsureDataFresh. A visible view still rebuilds
        // synchronously, exactly as before - deferring it too would reorder it against the other
        // AnyApplied listeners, several of which read timeline data in the same dispatch.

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

        // IT LATCHES BOTH DIRECTIONS, and the second one is why it runs unconditionally rather than
        // only after a missed redraw. Nothing tells a VisualElement that an ancestor hid it either:
        // a tab switch and a collapsed panel write `display` on an ancestor, fire no event here, and
        // leave this timeline holding every element its last Draw rented - which UI Toolkit's panel
        // walk goes on visiting every frame (Docs/Plans/UI_PANEL_COST_PLAN.md). Waiting for a
        // MarkDirty to notice would never happen with the editor paused, which is exactly the state
        // the cost was reported in. One parent-chain walk five times a second, per timeline, buys
        // both halves.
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

        /// <summary>
        /// Keeps _viewHorizontal's (frame ruler) and _viewVertical's (lane labels) own content
        /// viewport width/height in lockstep with _view's (the only one of the three ScrollViews
        /// that actually shows scrollers - see EditorScreen.uxml's horizontal-scroller-visibility=
        /// "Hidden"/vertical-scroller-visibility="Hidden" on the other two). A Hidden scroller
        /// reserves ZERO layout space, so without this, _viewHorizontal ends up exactly
        /// _view.verticalScroller's width WIDER than _view's real content viewport whenever that
        /// scroller is showing (content taller than the main viewport), and _viewVertical ends up
        /// exactly _view.horizontalScroller's height TALLER whenever that one is showing - frame
        /// ticks/lane labels drift out of alignment with the actual timeline content the further
        /// you scroll/zoom. Mirrors the reservation with real padding on the two side views
        /// instead, measured directly off _view's own scroller elements so it stays correct
        /// regardless of scrollbar width/theme/DPI, and self-corrects to 0 the moment a scroller
        /// hides again (Auto visibility).
        /// </summary>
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

        /// <summary>
        /// Создаёт слой внутри главного контейнера (_container). Слой растянут на весь
        /// контейнер, прозрачен для указателя и не участвует в layout соседей.
        ///
        /// Зачем: z-порядок детей в UI Toolkit = порядок добавления, а пулы отрисовщиков
        /// досоздают элементы ЛЕНИВО - без слоёв новый элемент "нижнего" отрисовщика,
        /// созданный во время скролла, добавился бы в конец _container и оказался ПОВЕРХ
        /// всех. Слои фиксируют z-порядок раз и навсегда порядком их создания
        /// (= порядком регистрации отрисовщиков), независимо от ленивого пополнения пулов.
        /// Каждый drawer главного контейнера обязан класть элементы только в свой слой.
        /// </summary>
        public VisualElement CreateContentLayer(string layerName = null) => CreateLayer(_container, layerName);

        /// <summary>
        /// То же самое, но для _containerHorizontal (линейка кадров). Нужно для того,
        /// чтобы, например, ручка курсора времени гарантированно рисовалась поверх
        /// подписей кадров независимо от того, когда пул FrameTextDrawer лениво
        /// дозадаст очередной Label.
        /// </summary>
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

        // Фасад над TimelineSegmentTree для наследников и отрисовщиков.
        // ВАЖНО (соглашение): элементы хранятся в дереве в КАДРАХ и ЛЕЙНАХ,
        // а не в пикселях (StartX = кадр, Width = длительность в кадрах, Lane = дорожка).
        // Конверсия в пиксели - на стороне отрисовщиков через их конфиг
        // (PixelsPerFrame * Scale по X, LaneHeight как есть по Y). Благодаря этому зум не требует
        // перестройки индекса на сотни тысяч элементов.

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

        // A rebuild is what every timeline here does after every applied operation, and every one
        // of them already holds its own `_items` dictionary of exactly what belongs in the index -
        // so the index is REPLACED FROM IT in one pass rather than filled an item at a time. See
        // TimelineSegmentTree.Build for why one sorted insert per item was the wrong shape.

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

            /// <summary>
            /// === (new) === Default minimum lane (Layer value) shown even when no object on
            /// the level currently uses a layer this low. Actual range still expands to fit
            /// real data - see LevelTimelineView.RebuildFromLevelState - this is just the floor.
            /// </summary>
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