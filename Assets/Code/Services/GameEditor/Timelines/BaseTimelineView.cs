using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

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

        private readonly Button _toolSelection;
        private readonly Button _toolTrim;
        private readonly Button _toolBlade;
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

        private readonly KeybindingsService _keybindings;
        private readonly TimelineToolModeService _toolMode;
        private readonly float _snapThresholdPx;
        private readonly List<int> _snapCandidates = new(64);
        public readonly Config ConfigData;

        private TimelineSegmentTree _timelineTree;
        public readonly CompositeDisposable Disposables;

        /// <summary> The editor's shared context menu - this timeline fills it, it doesn't own it. </summary>
        protected readonly ContextMenuView ContextMenu;

        private readonly float _secondaryPressMoveThreshold;

        protected BaseTimelineView(KeybindingsService keybindings, TimelineToolModeService toolMode,
            ContextMenuView contextMenu, Config configData, float snapThresholdPx,
            float secondaryPressMoveThreshold, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _toolMode = toolMode;
            _snapThresholdPx = snapThresholdPx;
            _secondaryPressMoveThreshold = secondaryPressMoveThreshold;
            ContextMenu = contextMenu;
            ConfigData = configData;

            _view = Root.Q<ScrollView>("timeline-view");
            _viewHorizontal = Root.Q<ScrollView>("timeline-horizontal-view");
            _viewVertical = Root.Q<ScrollView>("timeline-vertical-view");
            Toolbar = Root.Q<VisualElement>("timeline-buttons");

            _container = _view.Q<VisualElement>("timeline-container");
            _containerHorizontal = _viewHorizontal.Q<VisualElement>("timeline-horizontal-container");
            _containerVertical = _viewVertical.Q<VisualElement>("timeline-vertical-container");

            _reset = Toolbar.Q<Button>("timeline-reset");

            // The three tool buttons are absent ENTIRELY from the tabs that cannot honour them (a
            // keyframe point has no span to trim and nothing to cut in half, which leaves Selection
            // as the only mode there - and a radio group of one is worth no space). Every lookup
            // below is therefore null-checked: which buttons a tab carries is authored in UXML and
            // must not be able to take the whole timeline down with it.
            _toolSelection = Toolbar.Q<Button>("timeline-tool-selection");
            _toolTrim = Toolbar.Q<Button>("timeline-tool-trim");
            _toolBlade = Toolbar.Q<Button>("timeline-tool-blade");
            _toolSnap = Toolbar.Q<Button>("timeline-snap");
            _toolBeatSnap = Toolbar.Q<Button>("timeline-beat-snap");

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
            _viewHorizontal.horizontalScroller.SubscribeValueChanged(ViewHorizontal_OnScrollerHorizontal).AddTo(Disposables);
            _viewVertical.verticalScroller.SubscribeValueChanged(ViewVertical_OnScrollerVertical).AddTo(Disposables);

            _view.SubscribeCallback<WheelEvent>(View_OnWheelEvent).AddTo(Disposables);
            _viewHorizontal.SubscribeCallback<WheelEvent>(ViewHorizontal_OnWheelEvent).AddTo(Disposables);
            _viewVertical.SubscribeCallback<WheelEvent>(ViewVertical_OnWheelEvent).AddTo(Disposables);
            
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

            SetupToolButtons();

            _onClicked.AddTo(Disposables);
            _horizontalAreaScrubbed.AddTo(Disposables);

            InitializeContextMenu();

            base.InitializeImpl();
            return;

            void OnReset(ClickEvent _) => OnResetClicked();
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
            StopHiddenRetry();

            for (var i = 0; i < _drawers.Count; i++)
                _drawers[i].Dispose();
            _drawers.Clear();
            
            _timelineTree.Dispose();
            Disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            OnFocusMarkerClicked();
        }

        #region PointerEvents
        
        // === (fix #5) === пинч отслеживается независимо от однопальцевого драга: второй
        // одновременный указатель переводит жест в режим зума и отменяет обычный пан.
        private void View_OnDownEvent(PointerDownEvent e)
        {
            TrackPinchDown(e);
            if (_pinchPointers.Count >= 2) return; // палец #2 — это уже пинч, обычный драг не начинаем
            OnDown(e, TimelineArea.Main);
        }
        private void View_OnMoveEvent(PointerMoveEvent e)
        {
            TrackPinchMove(e);
            if (_pinchPointers.Count >= 2) return; // пинч владеет жестом — подавляем пан на это движение
            OnMove(e, TimelineArea.Main);
        }
        private void View_OnUpEvent(PointerUpEvent e)
        {
            TrackPinchUp(e);
            OnUp(e, TimelineArea.Main);
        }
        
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
        /// пространстве (смещение скроллера + локальная позиция) — том же, что использует
        /// TimelineDrawContext.ViewportPosition — поэтому дровер конвертирует её в свои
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

        private TimelineArea _activeArea = TimelineArea.None;
        private float2 _startPosition;
        private float2 _startScrollerValues;

        private void OnDown(PointerDownEvent e, TimelineArea area)
        {
            if (e.button != 0) return; // left button only - right button is the context menu, see ContextClickEvent handling below
            if (_activeArea != TimelineArea.None) return;
            _activeArea = area;

            _startPosition = e.localPosition.ToFloat2();
            _startScrollerValues = new float2(_view.horizontalScroller.value, _view.verticalScroller.value);
            
            ((VisualElement)e.currentTarget).CapturePointer(e.pointerId);
            
            if (area == TimelineArea.Horizontal)
                RaiseHorizontalScrub(_startPosition);
        }
        private void OnMove(PointerMoveEvent e, TimelineArea area)
        {
            if (_activeArea == TimelineArea.None || _activeArea != area) return;

            var position = e.localPosition.ToFloat2();
            
            if (area == TimelineArea.Horizontal)
            {
                RaiseHorizontalScrub(position);
                return;
            }
            
            var diffPosition = position - _startPosition;
            var diffValues = _startScrollerValues - diffPosition;
            
            if (_activeArea != TimelineArea.Vertical) SetHorizontal(diffValues.x);
            if (_activeArea != TimelineArea.Horizontal) SetVertical(diffValues.y);
        }
        private void OnUp(PointerUpEvent e, TimelineArea area)
        {
            // релиз захвата — безусловно, независимо от того, актуален ли ещё _activeArea
            // (пинч мог его сбросить в None раньше, если второй палец лёг поверх первого драга)
            var target = (VisualElement)e.currentTarget;
            if (target.HasPointerCapture(e.pointerId))
                target.ReleasePointer(e.pointerId);

            if (_activeArea != area) return;
            _activeArea = TimelineArea.None;

            var position = e.localPosition.ToFloat2();
            var click = BHMath.Approximately(position, _startPosition);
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
        // opens nothing at all. Items here are drag targets first - moved, trimmed, slipped, bladed -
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
            var scrollerOffset = new float2(_view.horizontalScroller.value, _view.verticalScroller.value);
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
        protected virtual void BuildContextMenu(List<ContextMenuItem> items) { }

        /// <summary> Whether a press at this content position landed on an item - answered by the
        /// concrete timeline, which owns the items drawer holding the spatial index. </summary>
        protected virtual bool IsOverItem(float2 contentPosition) => false;

        #endregion

        #region Pinch to zoom (mobile)

        private readonly Dictionary<int, float2> _pinchPointers = new(2);
        private float _pinchStartDistance;
        private float _pinchStartScale;

        private void TrackPinchDown(PointerDownEvent e)
        {
            _pinchPointers[e.pointerId] = e.localPosition.ToFloat2();

            if (_pinchPointers.Count == 2)
            {
                // второй палец лёг на экран — прерываем обычный однопальцевый пан, если он уже шёл
                _activeArea = TimelineArea.None;
                _pinchStartDistance = math.max(GetPinchDistance(), 1e-3f);
                _pinchStartScale = _scale;
            }
        }
        private void TrackPinchMove(PointerMoveEvent e)
        {
            if (!_pinchPointers.ContainsKey(e.pointerId)) return;
            _pinchPointers[e.pointerId] = e.localPosition.ToFloat2();

            if (_pinchPointers.Count != 2) return;

            var distance = GetPinchDistance();
            var factor = distance / _pinchStartDistance;
            SetScale(_pinchStartScale * factor); // SetScale сам клэмпит по _inputConfig
        }
        private void TrackPinchUp(PointerUpEvent e)
        {
            _pinchPointers.Remove(e.pointerId);
        }

        private float GetPinchDistance()
        {
            using var enumerator = _pinchPointers.Values.GetEnumerator();
            enumerator.MoveNext();
            var a = enumerator.Current;
            enumerator.MoveNext();
            var b = enumerator.Current;
            return math.distance(a, b);
        }

        #endregion

        #region Wheel Events

        private void View_OnWheelEvent(WheelEvent e) => OnWheel(e, _view);
        private void ViewHorizontal_OnWheelEvent(WheelEvent e) => OnWheel(e, _viewHorizontal);
        private void ViewVertical_OnWheelEvent(WheelEvent e) => OnWheel(e, _viewVertical);

        private void OnWheel(WheelEvent e, VisualElement view)
        {
            var ctrlHeld = _keybindings.ControlAction.IsPressed();
            var shiftHeld = _keybindings.ShiftAction.IsPressed();

            if (ctrlHeld)
            {
                SetHorizontal(_view.horizontalScroller.value + e.delta.y * ConfigData.panWheelSensitivity);
                
                e.StopPropagation();
                view.focusController.IgnoreEvent(e);
#pragma warning disable CS0618 // Type or member is obsolete
                e.PreventDefault();
#pragma warning restore CS0618 // Type or member is obsolete
            }
            else if (shiftHeld)
            {
                var factor = 1f - e.delta.y * ConfigData.zoomWheelSensitivity;
                SetScale(_scale * factor); // SetScale сам клэмпит по _inputConfig
                
                e.StopPropagation();
                view.focusController.IgnoreEvent(e);
#pragma warning disable CS0618 // Type or member is obsolete
                e.PreventDefault();
#pragma warning restore CS0618 // Type or member is obsolete
            }
            // без модификаторов — пропускаем нативный вертикальный скролл ScrollView как есть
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

        private void SetHorizontal(float value)
        {
            if (_updatingHorizontal) return;
            _updatingHorizontal = true;
            _view.horizontalScroller.value = value;
            _viewHorizontal.horizontalScroller.value = value;
            _updatingHorizontal = false;
            MarkDirty();
        }
        private void SetVertical(float value)
        {
            if (_updatingVertical) return;
            _updatingVertical = true;
            _view.verticalScroller.value = value;
            _viewVertical.verticalScroller.value = value;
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
            var contentX = _viewHorizontal.horizontalScroller.value + localPosition.x;
            _horizontalAreaScrubbed.OnNext(contentX);
        }

        private void RaiseClicked(TimelineArea area, float2 localPosition)
        {
            float2 scrollerOffset;
            switch (area)
            {
                case TimelineArea.Horizontal:
                    scrollerOffset = new float2(_viewHorizontal.horizontalScroller.value, 0f);
                    break;
                case TimelineArea.Vertical:
                    scrollerOffset = new float2(0f, _viewVertical.verticalScroller.value);
                    break;
                case TimelineArea.Main:
                    scrollerOffset = new float2(_view.horizontalScroller.value, _view.verticalScroller.value);
                    break;
                case TimelineArea.None:
                default:
                    throw new ArgumentOutOfRangeException(nameof(area), area, null);
            }

            var e = new TimelineClickEvent(scrollerOffset + localPosition, area);
            _onClicked.OnNext(e);
        }

        #endregion

        #region Focus / Reset (buttons)

        // Отдельная ссылка на маркер, НЕ связанная с RegisterDrawer/порядком слоёв — тот
        // по-прежнему отвечает только за z-порядок отрисовки. Эта ссылка нужна ТОЛЬКО для
        // того, чтобы Focus() мог перевести кадр в пиксели (через PixelsPerFrame маркера)
        // и чтобы кнопка "камера" знала, на какой именно кадр наводиться (CurrentFrame).
        private TimeArrowDrawer _timeArrow;

        /// <summary>
        /// Регистрирует маркер (курсор времени). Вызывай отдельно от RegisterDrawer —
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

            var frame = _timeArrow?.CurrentFrame ?? int.MinValue;
            // The written flag is what makes the FIRST write happen at all - the label's authored
            // text and the arrow's starting frame usually already agree, and a plain equality guard
            // would then leave a Prefab timeline (which has no arrow) showing the authored text
            // forever.
            if (_timeLabelWritten && frame == _shownTimeLabelFrame) return; // a text write is layout plus text shaping

            _shownTimeLabelFrame = frame;
            _timeLabelWritten = true;
            _timeLabel.text = frame == int.MinValue ? "—" : frame.ToString();
        }

        /// <summary>
        /// Shows/hides everything around the timeline that is NOT inside its body - the button row,
        /// and whatever else a concrete view passes in (the Prefab breadcrumb). Those used to live
        /// inside the body and hid with it; they are siblings now, so a view swapping the body for
        /// a placeholder has to hide them explicitly or they float over the placeholder.
        /// </summary>
        protected void SetChromeVisible(bool visible, params VisualElement[] extra)
        {
            var display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (Toolbar != null) Toolbar.style.display = display;

            if (extra == null) return;
            for (var i = 0; i < extra.Length; i++)
                if (extra[i] != null)
                    extra[i].style.display = display;
        }

        /// <summary>
        /// Прокручивает главный вьюпорт так, чтобы указанный кадр оказался в его центре.
        /// Требует зарегистрированного через SetTimeArrow маркера (для конверсии кадр -> пиксели
        /// через его PixelsPerFrame) — без него это no-op.
        /// </summary>
        public void Focus(int frame)
        {
            if (_timeArrow == null) return;

            var contentX = (frame + StartPadFrames) * _timeArrow.PixelsPerFrame * _scale;
            var viewportWidth = _view.contentViewport.layout.width;
            if (float.IsNaN(viewportWidth)) viewportWidth = 0f; // layout ещё не посчитан — прижмёмся к левому краю

            SetHorizontal(contentX - viewportWidth * 0.5f);
        }

        /// <summary>
        /// Scrolls the main viewport so the given lane is vertically centered (the lane's own
        /// middle, not its top edge) - the vertical counterpart to Focus(frame). Doesn't need a
        /// TimeArrow (a lane isn't tied to the time cursor), only ConfigData.laneHeight.
        /// </summary>
        public void FocusLane(int lane)
        {
            var laneHeight = ConfigData.laneHeight * _scale;
            var contentY = (lane - MinLane) * laneHeight + laneHeight * 0.5f;
            var viewportHeight = _view.contentViewport.layout.height;
            if (float.IsNaN(viewportHeight)) viewportHeight = 0f; // layout ещё не посчитан — прижмёмся к верхнему краю

            SetVertical(contentY - viewportHeight * 0.5f);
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

        /// <summary>
        /// Дефолтное поведение кнопки "reset" — сброс масштаба к 1. Virtual, чтобы
        /// LevelTimelineView мог дополнить своим через override + base.Reset()
        /// (например, заодно сбросить прокрутку или тестовые данные).
        /// </summary>
        protected virtual void Reset()
        {
            SetScale(1f);
        }

        private void OnResetClicked()
        {
            Reset();
        }

        #endregion

        #region Tool mode / snapping

        /// <summary> Which of the three tools this timeline can honour. Selection-only by default;
        /// a timeline whose items carry a real span overrides it. </summary>
        protected virtual TimelineToolModeMask SupportedModes => TimelineToolModeMask.Selection;

        /// <summary> The tool a gesture on THIS timeline performs right now - the global mode
        /// folded through what this timeline supports. </summary>
        protected TimelineToolMode ActiveTool => _toolMode.Resolve(SupportedModes);

        protected bool SnapEnabled => _toolMode.SnapEnabled;

        /// <summary> Pixels one frame occupies at the current zoom. </summary>
        protected float FrameWidth => ConfigData.pixelsPerFrame * _scale;

        private void SetupToolButtons()
        {
            // A radio group of plain Buttons plus one independent toggle, exactly like the gizmo
            // row in EditorView - ButtonMaskGroupWrapper models N independent toggles, which this
            // is not.
            Subscribe(_toolSelection, TimelineToolMode.Selection);
            Subscribe(_toolTrim, TimelineToolMode.Trim);
            Subscribe(_toolBlade, TimelineToolMode.Blade);

            _toolMode.OnModeChanged.Subscribe(OnToolModeChanged).AddTo(Disposables);
            RefreshToolButtons(_toolMode.ActiveMode);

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
            return;

            void Subscribe(Button button, TimelineToolMode mode)
            {
                if (button == null) return;
                button.SubscribeCallback<ClickEvent>(_ => _toolMode.SetMode(mode)).AddTo(Disposables);
            }
        }

        private void OnToolModeChanged(TimelineToolMode mode)
        {
            RefreshToolButtons(mode);
            OnToolChanged(_toolMode.Resolve(SupportedModes));
        }

        private void RefreshToolButtons(TimelineToolMode mode)
        {
            _toolSelection?.SetCheckedPseudoState(mode == TimelineToolMode.Selection);
            _toolTrim?.SetCheckedPseudoState(mode == TimelineToolMode.Trim);
            _toolBlade?.SetCheckedPseudoState(mode == TimelineToolMode.Blade);
        }

        /// <summary> Called with the tool this timeline actually ends up in whenever the global one
        /// changes - concrete views push it into their own TimelineItemsDrawer. </summary>
        protected virtual void OnToolChanged(TimelineToolMode tool) { }

        /// <summary> Beat snapping was toggled - a view drawing the grid rebuilds it (see
        /// TimelineBeatBinding). Does nothing by default: a timeline without a grid has nothing to
        /// rebuild. </summary>
        protected virtual void OnBeatGridChanged() { }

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
        private float _scale = 1f;

        public float2 SizeDelta => _sizeDelta;
        public float Scale => _scale;

        /// <summary> Inclusive lower bound of the currently shown lane range. </summary>
        public int MinLane { get; private set; }
        /// <summary> Exclusive upper bound of the currently shown lane range (last real lane is MaxLane - 1). </summary>
        public int MaxLane { get; private set; }

        /// <summary>
        /// Extra scrollable frames reserved BEFORE real frame 0 - grid lines/labels/the time-arrow
        /// handle are drawn into this space same as the (pre-existing, per-view) padding after the
        /// last real frame, but nothing can actually be added there (concrete views still clamp
        /// their own click-to-add frame math to [FrameRules.MinFrame, ...]). Exists so a
        /// point/handle centered exactly ON frame 0 isn't half-clipped by the ScrollView's own
        /// left edge, and so "fit all frames" zoom doesn't need a sliver of horizontal scrollbar
        /// just to reveal that overhang. See TimelineItemsDrawer/TimeArrowDrawer/FrameTextDrawer -
        /// every frame-&gt;pixel conversion adds this, every pixel-&gt;frame conversion subtracts it;
        /// FrameLinesDrawer needs no change since it only ever positions relative to content-local
        /// pixels already widened to include this pad.
        /// </summary>
        public int StartPadFrames { get; private set; }

        public void SetSizeHorizontal(int value, int startPadFrames = 0)
        {
            StartPadFrames = startPadFrames;
            _sizeDelta.x = (value + startPadFrames) * ConfigData.pixelsPerFrame;
            UpdateContainers();
        }

        /// <summary>
        /// === (new, real-data lanes) === Sets the vertical range shown by the timeline in
        /// terms of an ACTUAL [minLane, maxLane) range rather than a 0-based count. Unlike
        /// frame count, lanes now map 1:1 to the level's object Layer values, which can be
        /// negative (see ValueRules.MinLayer/MaxLayer, roughly [-1000, 1000]) — content
        /// height and every lane&lt;-&gt;pixel conversion in the drawers (TimelineItemsDrawer,
        /// LaneTextDrawer) is relative to MinLane, NOT to 0. SetSizeVertical/SetSize(int2)
        /// below are kept for callers that genuinely want simple 0-based lane counts (e.g.
        /// FillTestData) — don't mix the two on the same view.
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
            _scale = math.clamp(value, ConfigData.minScale, ConfigData.maxScale);
            UpdateContainers();
        }
        private void UpdateContainers()
        {
            var size = _sizeDelta * _scale;
            var width = new StyleLength(size.x);
            var height = new StyleLength(size.y);
            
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
        private IVisualElementScheduledItem _hiddenRetry;

        /// <summary> How often a timeline that skipped a redraw while hidden re-checks whether it
        /// became visible again. Only walks the parent chain - no layout, no drawing. </summary>
        private const long HiddenRetryIntervalMs = 200;

        /// <summary>
        /// Регистрирует отрисовщик. Инициализация происходит сразу (drawer создаёт
        /// и прогревает свой пул), первая отрисовка — на ближайшем тике UI.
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
        /// в ОДИН Redraw на ближайшем тике планировщика UI Toolkit — драг мыши,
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
        // кадра (драг маркера, проигрывание), а полный Redraw — это Query по дереву отрезков плюс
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
            if (_redrawScheduled) return; // полная (или такая же) отрисовка уже запланирована — она нарисует и маркер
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

        private void Redraw(bool arrowOnly)
        {
            // A collapsed panel / unselected tab keeps ticking this view's scheduled items, and a
            // hidden subtree's own layout values stay frozen at whatever they were - so the work
            // would be done against stale geometry and thrown away. Nothing tells a VisualElement
            // "an ancestor became visible again", hence the cheap parent-chain poll below rather
            // than a GeometryChangedEvent (which does not fire when the restored layout matches
            // the frozen one).
            if (!Root.IsDisplayedInHierarchy())
            {
                _redrawMissed = true;
                StartHiddenRetry();
                return;
            }

            var viewportLayout = _view.contentViewport.layout;
            if (float.IsNaN(viewportLayout.width) || float.IsNaN(viewportLayout.height))
                return; // layout ещё не рассчитан — дождёмся GeometryChangedEvent

            // Долг полной отрисовки, накопленный в скрытом состоянии, старше любой отрисовки
            // маркера: та рисует подмножество, поэтому погасить им долг нельзя.
            if (_redrawMissed) arrowOnly = false;
            _redrawMissed = false;

            var context = new TimelineDrawContext(
                new float2(_view.horizontalScroller.value, _view.verticalScroller.value),
                new float2(viewportLayout.width, viewportLayout.height),
                _sizeDelta * _scale,
                _scale);

            RefreshTimeLabel();

            if (arrowOnly)
            {
                _timeArrow?.Draw(in context);
                return;
            }

            for (var i = 0; i < _drawers.Count; i++)
                _drawers[i].Draw(in context);
        }

        private void StartHiddenRetry()
        {
            if (_hiddenRetry != null) return;
            _hiddenRetry = Root.schedule.Execute(CheckBecameVisible).Every(HiddenRetryIntervalMs);
        }
        private void StopHiddenRetry()
        {
            _hiddenRetry?.Pause();
            _hiddenRetry = null;
        }
        private void CheckBecameVisible()
        {
            if (!Root.IsDisplayedInHierarchy()) return;

            StopHiddenRetry();
            if (!_redrawMissed) return;
            _redrawMissed = false;
            MarkDirty();
        }

        private void OnViewportGeometryChanged(GeometryChangedEvent e)
        {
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
                ? _view.verticalScroller.resolvedStyle.width : 0f;
            var horizontalGutter = _view.horizontalScroller.resolvedStyle.display == DisplayStyle.Flex
                ? _view.horizontalScroller.resolvedStyle.height : 0f;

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
        /// досоздают элементы ЛЕНИВО — без слоёв новый элемент "нижнего" отрисовщика,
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
        public VisualElement CreateHorizontalLayer(string layerName = null) => CreateLayer(_containerHorizontal, layerName);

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
        // Конверсия в пиксели — на стороне отрисовщиков через их конфиг
        // (PixelsPerFrame/LaneHeight * Scale). Благодаря этому зум не требует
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

        /// <summary>
        /// === (new, real-data integration) === Clears the whole spatial index. Used when
        /// swapping in a fresh set of real data (e.g. after undo/redo or a new level load)
        /// via a full rebuild rather than a diff — see LevelTimelineView.RebuildFromLevelState.
        /// Disposes and recreates the tree instead of relying on a bulk-clear API that may or
        /// may not exist on TimelineSegmentTree — adjust to a direct .Clear() call if it does.
        /// </summary>
        public void ClearTimeline()
        {
            _timelineTree.Dispose();
            _timelineTree = new TimelineSegmentTree(Allocator.Persistent);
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
            /// <summary> Минимальный Scale. </summary>
            public float minScale;
            /// <summary> Максимальный Scale. </summary>
            public float maxScale;
            /// <summary> Мультипликативная чувствительность зума на единицу WheelEvent.delta.y (shift+wheel). </summary>
            public float zoomWheelSensitivity;
            /// <summary> Чувствительность горизонтального пана в px на единицу WheelEvent.delta.y (ctrl+wheel). </summary>
            public float panWheelSensitivity;
        
            /// <summary> Width of one frame in pixels at Scale = 1. </summary>
            public float pixelsPerFrame;
            /// <summary> Height of one lane in pixels at Scale = 1. </summary>
            public float laneHeight;

            /// <summary>
            /// === (new) === Default minimum lane (Layer value) shown even when no object on
            /// the level currently uses a layer this low. Actual range still expands to fit
            /// real data — see LevelTimelineView.RebuildFromLevelState — this is just the floor.
            /// </summary>
            public int defaultMinLane;
            /// <summary> === (new) === Same as defaultMinLane, but the ceiling. </summary>
            public int defaultMaxLane;

            /// <summary> Seconds the "focus marker" button must be held before it starts
            /// continuously re-centering the view on the time arrow every frame (see
            /// BaseTimelineView.OnFocusMarkerPointerDown) - a tap shorter than this just runs the
            /// existing single Focus() via its ClickEvent handler. </summary>
            public float focusMarkerHoldDelay;

            public Config(float minScale, float maxScale,
                float zoomWheelSensitivity, float panWheelSensitivity,
                float pixelsPerFrame, float laneHeight)
            {
                this.minScale = minScale;
                this.maxScale = maxScale;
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
                minScale = 0.1f,
                maxScale = 4f,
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