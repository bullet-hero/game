using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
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
        
        private readonly Button _focusMarker;
        private readonly Button _reset;
        private IVisualElementScheduledItem _focusMarkerFollow;

        private readonly KeybindingsService _keybindings;
        public readonly Config ConfigData;

        private TimelineSegmentTree _timelineTree;
        public readonly CompositeDisposable Disposables;
        
        protected BaseTimelineView(KeybindingsService keybindings, Config configData, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            ConfigData = configData;

            _view = Root.Q<ScrollView>("timeline-view");
            _viewHorizontal = Root.Q<ScrollView>("timeline-horizontal-view");
            _viewVertical = Root.Q<ScrollView>("timeline-vertical-view");
            var timelineContextButtons = Root.Q<VisualElement>("timeline-context-buttons");
            
            _container = _view.Q<VisualElement>("timeline-container");
            _containerHorizontal = _viewHorizontal.Q<VisualElement>("timeline-horizontal-container");
            _containerVertical = _viewVertical.Q<VisualElement>("timeline-vertical-container");
            
            _focusMarker = timelineContextButtons.Q<Button>("timeline-focus-marker");
            _reset = timelineContextButtons.Q<Button>("timeline-reset");

            // Lane range defaults to ConfigData's [defaultMinLane, defaultMaxLane) until
            // SetLaneRange() is called with real data-derived bounds.
            MinLane = configData.defaultMinLane;
            MaxLane = configData.defaultMaxLane;

            _timelineTree = new TimelineSegmentTree(Allocator.Persistent);
            Disposables = new CompositeDisposable(32);
        }

        protected override void InitializeImpl()
        {
            // Not optional and not a micro-optimization: without these three the timeline renders
            // nothing at all. See ClearGroupTransform.
            ClearGroupTransform(_view);
            ClearGroupTransform(_viewHorizontal);
            ClearGroupTransform(_viewVertical);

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
            
            _focusMarker.SubscribeCallback<ClickEvent>(OnFocusMarker).AddTo(Disposables);
            _focusMarker.SubscribeCallback<PointerDownEvent>(OnFocusMarkerPointerDown, TrickleDown.TrickleDown).AddTo(Disposables);
            _focusMarker.SubscribeCallback<PointerUpEvent>(OnFocusMarkerPointerUp, TrickleDown.TrickleDown).AddTo(Disposables);
            _focusMarker.SubscribeCallback<PointerCaptureOutEvent>(OnFocusMarkerPointerCaptureOut).AddTo(Disposables);
            _reset.SubscribeCallback<ClickEvent>(OnReset).AddTo(Disposables);

            _onClicked.AddTo(Disposables);
            _horizontalAreaScrubbed.AddTo(Disposables);

            InitializeContextMenu();

            base.InitializeImpl();
            return;

            void OnFocusMarker(ClickEvent _) => OnFocusMarkerClicked();
            void OnReset(ClickEvent _) => OnResetClicked();
            void OnFocusMarkerPointerDown(PointerDownEvent _) => StartFocusMarkerFollow();
            void OnFocusMarkerPointerUp(PointerUpEvent _) => StopFocusMarkerFollow();
            void OnFocusMarkerPointerCaptureOut(PointerCaptureOutEvent _) => StopFocusMarkerFollow();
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

        private VisualElement _contextMenuBackdrop;
        private VisualElement _contextMenu;
        private int _contextClickPointerId = -1;
        private float2 _contextClickStartPosition;

        /// <summary>
        /// Content-pixel position (same space as TimelineClickEvent.ContentPosition, Main area
        /// only) of the right-click that last opened the context menu — saved so a menu action
        /// can create something exactly where the user right-clicked. BaseTimelineView itself
        /// doesn't know pixelsPerFrame/laneHeight (that's TimelineItemsDrawer.Config, per
        /// concrete view) — concrete views convert this to frame/lane themselves, e.g. via
        /// TimelineItemsDrawer.ContentToFrameLane.
        /// </summary>
        public float2 ContextMenuClickPosition { get; private set; }

        private void InitializeContextMenu()
        {
            // Full-Root backdrop, not just over _view - escapes ScrollView clipping (the menu
            // itself is a child of the backdrop, both added directly to Root) and doubles as the
            // "click outside closes the menu" catcher (see OnContextMenuBackdropDown).
            _contextMenuBackdrop = new VisualElement { name = "timeline-context-menu-backdrop" };
            _contextMenuBackdrop.style.position = new StyleEnum<Position>(Position.Absolute);
            _contextMenuBackdrop.style.left = 0f;
            _contextMenuBackdrop.style.top = 0f;
            _contextMenuBackdrop.style.right = 0f;
            _contextMenuBackdrop.style.bottom = 0f;
            _contextMenuBackdrop.style.display = DisplayStyle.None;
            Root.Add(_contextMenuBackdrop);

            _contextMenu = new VisualElement { name = "timeline-context-menu" };
            _contextMenu.AddToClassList("container1");
            _contextMenu.style.position = new StyleEnum<Position>(Position.Absolute);
            _contextMenu.style.flexDirection = FlexDirection.Row;
            _contextMenuBackdrop.Add(_contextMenu);

            _contextMenuBackdrop.SubscribeCallback<PointerDownEvent>(OnContextMenuBackdropDown).AddTo(Disposables);

            // Right-click detection deliberately does NOT use ContextClickEvent (MouseEventBase
            // family) - that event is unreliable/inconsistent across runtime UI Toolkit panels.
            // PointerDownEvent/PointerUpEvent (the same family OnDown/OnUp already use for the
            // left-button pan/click gesture, see e.button != 0 guard in OnDown) fire reliably for
            // every button, so button 1 (right) is tracked here the same way button 0 is tracked
            // there: down starts tracking, up within a small distance = a click, not a drag.
            _view.SubscribeCallback<PointerDownEvent>(OnMainContextPointerDown).AddTo(Disposables);
            _view.SubscribeCallback<PointerUpEvent>(OnMainContextPointerUp).AddTo(Disposables);
        }

        private void OnMainContextPointerDown(PointerDownEvent e)
        {
            if (e.button != 1) return;
            if (_contextClickPointerId != -1) return;

            _contextClickPointerId = e.pointerId;
            _contextClickStartPosition = e.localPosition.ToFloat2();
        }
        private void OnMainContextPointerUp(PointerUpEvent e)
        {
            if (e.pointerId != _contextClickPointerId) return;
            _contextClickPointerId = -1;

            var position = e.localPosition.ToFloat2();
            if (!BHMath.Approximately(position, _contextClickStartPosition)) return; // dragged, not a click

            var scrollerOffset = new float2(_view.horizontalScroller.value, _view.verticalScroller.value);
            ContextMenuClickPosition = scrollerOffset + position;

            var menuPosition = Root.WorldToLocal(e.position).ToFloat2();
            ShowContextMenu(menuPosition);
        }

        // Only a click landing directly on the backdrop (empty space, not the menu or one of its
        // buttons — those are descendants, so e.target there is the button/menu, not the
        // backdrop) dismisses the menu. Checked on PointerDown (not ClickEvent) so a button press
        // still sees the menu in place when its own ClickEvent fires on release.
        private void OnContextMenuBackdropDown(PointerDownEvent e)
        {
            if (e.target != _contextMenuBackdrop) return;
            HideContextMenu();
        }

        private void ShowContextMenu(float2 rootLocalPosition)
        {
            _contextMenu.style.left = rootLocalPosition.x;
            _contextMenu.style.top = rootLocalPosition.y;
            _contextMenuBackdrop.style.display = DisplayStyle.Flex;
        }

        public void HideContextMenu()
        {
            _contextMenuBackdrop.style.display = DisplayStyle.None;
        }

        /// <summary>
        /// Adds one button to the context menu — concrete views populate this once (e.g. in
        /// their own constructor/InitializeImpl), not per-click; the same set of buttons is
        /// reused for every right-click, only ContextMenuClickPosition changes. The menu auto-
        /// hides after invoking onClick, same as the Contextual pickers' Pick() convention.
        /// </summary>
        public Button AddContextMenuButton(string text, Action onClick)
        {
            var button = new Button { text = text };
            button.AddToClassList("btn1");
            button.SubscribeCallback<ClickEvent>(_ =>
            {
                HideContextMenu();
                onClick();
            }).AddTo(Disposables);
            _contextMenu.Add(button);
            return button;
        }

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
        public void SetTimeArrow(TimeArrowDrawer timeArrow) => _timeArrow = timeArrow;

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
        /// Holding "focus marker" (instead of a plain click/tap) keeps the view centered on the
        /// arrow every frame - e.g. scrubbing/playing while held keeps the playhead in view
        /// without repeated clicking. StartingIn(delay) means the FIRST FollowMarker call only
        /// fires after ConfigData.focusMarkerHoldDelay - a short tap never engages this at all,
        /// it just runs the existing single-shot OnFocusMarkerClicked via the ClickEvent handler.
        /// Every(0) then repeats as fast as the panel itself updates (effectively every frame)
        /// until StopFocusMarkerFollow pauses it.
        /// </summary>
        private void StartFocusMarkerFollow()
        {
            _focusMarkerFollow?.Pause();
            var delayMs = (long)(ConfigData.focusMarkerHoldDelay * 1000);
            _focusMarkerFollow = _focusMarker.schedule.Execute(FollowMarker).StartingIn(delayMs).Every(1);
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

        // Was this file's own private helper, and the timelines were the first place the broken clip
        // surfaced - but it is a panel-wide problem (it also spills the inspector over its tab bar
        // and empties an open dropdown), so the implementation and the full explanation moved to
        // Shared's UIElementsExtensions.ClearGroupTransform. Every screen now gets one pass from
        // Services.Root's PanelClipFix; these three calls stay because a timeline is unusable
        // without them and must not depend on that pass having run first.
        private static void ClearGroupTransform(ScrollView view) => view.ClearGroupTransform();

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