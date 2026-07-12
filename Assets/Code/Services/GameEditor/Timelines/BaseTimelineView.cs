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

        private readonly KeybindingsService _keybindings;
        private readonly TimelineInputConfig _inputConfig;

        private TimelineSegmentTree _timelineTree;
        private readonly CompositeDisposable _disposables;
        
        protected BaseTimelineView(KeybindingsService keybindings, TimelineInputConfig inputConfig, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _inputConfig = inputConfig;

            _view = Root.Q<ScrollView>("timeline-view");
            _viewHorizontal = Root.Q<ScrollView>("timeline-horizontal-view");
            _viewVertical = Root.Q<ScrollView>("timeline-vertical-view");
            var timelineContextButtons = Root.Q<VisualElement>("timeline-context-buttons");
            
            _container = _view.Q<VisualElement>("timeline-container");
            _containerHorizontal = _viewHorizontal.Q<VisualElement>("timeline-horizontal-container");
            _containerVertical = _viewVertical.Q<VisualElement>("timeline-vertical-container");
            
            _focusMarker = timelineContextButtons.Q<Button>("timeline-focus-marker");
            _reset = timelineContextButtons.Q<Button>("timeline-reset");

            _timelineTree = new TimelineSegmentTree(Allocator.Persistent);
            _disposables = new CompositeDisposable(32);
        }

        protected override void InitializeImpl()
        {
            _view.SubscribeCallback<PointerDownEvent>(View_OnDownEvent).AddTo(_disposables);
            _view.SubscribeCallback<PointerMoveEvent>(View_OnMoveEvent).AddTo(_disposables);
            _view.SubscribeCallback<PointerUpEvent>(View_OnUpEvent).AddTo(_disposables);
            
            _viewHorizontal.SubscribeCallback<PointerDownEvent>(ViewHorizontal_OnDownEvent).AddTo(_disposables);
            _viewHorizontal.SubscribeCallback<PointerMoveEvent>(ViewHorizontal_OnMoveEvent).AddTo(_disposables);
            _viewHorizontal.SubscribeCallback<PointerUpEvent>(ViewHorizontal_OnUpEvent).AddTo(_disposables);
            
            _viewVertical.SubscribeCallback<PointerDownEvent>(ViewVertical_OnDownEvent).AddTo(_disposables);
            _viewVertical.SubscribeCallback<PointerMoveEvent>(ViewVertical_OnMoveEvent).AddTo(_disposables);
            _viewVertical.SubscribeCallback<PointerUpEvent>(ViewVertical_OnUpEvent).AddTo(_disposables);
            
            _view.horizontalScroller.SubscribeValueChanged(View_OnScrollerHorizontal).AddTo(_disposables);
            _view.verticalScroller.SubscribeValueChanged(View_OnScrollerVertical).AddTo(_disposables);
            _viewHorizontal.horizontalScroller.SubscribeValueChanged(ViewHorizontal_OnScrollerHorizontal).AddTo(_disposables);
            _viewVertical.verticalScroller.SubscribeValueChanged(ViewVertical_OnScrollerVertical).AddTo(_disposables);

            _view.SubscribeCallback<WheelEvent>(View_OnWheelEvent).AddTo(_disposables);
            _viewHorizontal.SubscribeCallback<WheelEvent>(ViewHorizontal_OnWheelEvent).AddTo(_disposables);
            _viewVertical.SubscribeCallback<WheelEvent>(ViewVertical_OnWheelEvent).AddTo(_disposables);
            
            _view.contentViewport.SubscribeCallback<GeometryChangedEvent>(OnViewportGeometryChanged).AddTo(_disposables);

            // === (buttons, new) ===
            _focusMarker.SubscribeCallback<ClickEvent>(OnFocusMarkerClicked).AddTo(_disposables);
            _reset.SubscribeCallback<ClickEvent>(OnResetClicked).AddTo(_disposables);
            
            base.InitializeImpl();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            
            for (var i = 0; i < _drawers.Count; i++)
                _drawers[i].Dispose();
            _drawers.Clear();
            
            _timelineTree.Dispose();
            _disposables.Dispose();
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
            if (_activeArea != TimelineArea.None) return;
            _activeArea = area;

            _startPosition = e.localPosition.ToFloat2();
            _startScrollerValues = new float2(_view.horizontalScroller.value, _view.verticalScroller.value);

            // === (fix #3) === без захвата указателя PointerMoveEvent/PointerUpEvent перестают
            // доставляться этому элементу, как только курсор выходит за его визуальные границы —
            // драг "залипает" ровно на границе viewport. CapturePointer гарантирует доставку
            // событий сюда же независимо от физического положения курсора до явного ReleasePointer.
            ((VisualElement)e.currentTarget).CapturePointer(e.pointerId);

            // === (fix #4) === линейка кадров больше не панится — клик сразу переносит курсор времени
            if (area == TimelineArea.Horizontal)
                RaiseHorizontalScrub(_startPosition);
        }
        private void OnMove(PointerMoveEvent e, TimelineArea area)
        {
            if (_activeArea == TimelineArea.None || _activeArea != area) return;

            var position = e.localPosition.ToFloat2();

            // === (fix #4) === удержание и движение внутри линейки — непрерывный скраб курсора,
            // обычное панорамирование для этой области полностью отключено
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

        #region Pinch to zoom (mobile, fix #5)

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

        private void View_OnWheelEvent(WheelEvent e) => OnWheel(e);
        private void ViewHorizontal_OnWheelEvent(WheelEvent e) => OnWheel(e);
        private void ViewVertical_OnWheelEvent(WheelEvent e) => OnWheel(e);

        private void OnWheel(WheelEvent e)
        {
            if (_keybindings == null) return; // сервис не подключён — оставляем нативный скролл везде

            // NB: намеренно читаем IsPressed() напрямую, а не через KeybindingsService.SubscribeControl/
            // SubscribeShift. Та подписка оборачивает только InputAction.performed (см. SubscribeImpl),
            // без парного "canceled"/release колбэка — держать флаг "зажато" по одним лишь performed-
            // событиям означало бы, что он залипнет в true после отпускания клавиши. IsPressed() —
            // корректный способ спросить ТЕКУЩЕЕ состояние тех же самых InputAction из сервиса.
            var ctrlHeld = _keybindings.ControlAction.IsPressed();
            var shiftHeld = _keybindings.ShiftAction.IsPressed();

            if (ctrlHeld)
            {
                SetHorizontal(_view.horizontalScroller.value + e.delta.y * _inputConfig.panWheelSensitivity);
                e.StopPropagation();
                // === (fix #2) === StopPropagation НЕ подавляет встроенный скролл самого ScrollView —
                // тот проверяет именно isDefaultPrevented, а не факт остановки propagation.
                // Без этого вызова зум/пан колесом всегда сопровождался ещё и нативным скроллом.
                e.PreventDefault();
            }
            else if (shiftHeld)
            {
                var factor = 1f - e.delta.y * _inputConfig.zoomWheelSensitivity;
                SetScale(_scale * factor); // SetScale сам клэмпит по _inputConfig
                e.StopPropagation();
                e.PreventDefault();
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

        private void SetHorizontal(float value)
        {
            _view.horizontalScroller.value = value;
            _viewHorizontal.horizontalScroller.value = value;
            MarkDirty();
        }
        private void SetVertical(float value)
        {
            _view.verticalScroller.value = value;
            _viewVertical.verticalScroller.value = value;
            MarkDirty();
        }
        
        #endregion

        #region Click / Scrub

        private readonly Subject<TimelineClickEvent> _onClicked = new();
        public IObservable<TimelineClickEvent> OnClicked => _onClicked;

        /// <summary>
        /// === (fix #4) === Content-space X внутри линейки кадров (_viewHorizontal), пока там
        /// зажата кнопка. Стреляет и на PointerDown (мгновенный клик), и на каждый PointerMove
        /// во время удержания (непрерывный скраб) — линейка больше не панится сама по себе.
        /// </summary>
        public event Action<float> HorizontalAreaScrubbed;

        private void RaiseHorizontalScrub(float2 localPosition)
        {
            var contentX = _viewHorizontal.horizontalScroller.value + localPosition.x;
            HorizontalAreaScrubbed?.Invoke(contentX);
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

        #region Focus / Reset (buttons, new)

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

            var contentX = frame * _timeArrow.PixelsPerFrame * _scale;
            var viewportWidth = _view.contentViewport.layout.width;
            if (float.IsNaN(viewportWidth)) viewportWidth = 0f; // layout ещё не посчитан — прижмёмся к левому краю

            SetHorizontal(contentX - viewportWidth * 0.5f);
        }

        private void OnFocusMarkerClicked(ClickEvent e)
        {
            if (_timeArrow == null) return;
            Focus(_timeArrow.CurrentFrame);
        }

        /// <summary>
        /// Дефолтное поведение кнопки "reset" — сброс масштаба к 1. Virtual, чтобы
        /// GlobalTimelineView мог дополнить своим через override + base.Reset()
        /// (например, заодно сбросить прокрутку или тестовые данные).
        /// </summary>
        protected virtual void Reset()
        {
            SetScale(1f);
        }
        private void OnResetClicked(ClickEvent e) => Reset();

        #endregion

        private float2 _sizeDelta;
        private float _scale = 1f;

        public float2 SizeDelta => _sizeDelta;
        public float Scale => _scale;
        
        public void SetSizeHorizontal(float value)
        {
            _sizeDelta.x = value;
            UpdateContainers();
        }
        public void SetSizeVertical(float value)
        {
            _sizeDelta.y = value;
            UpdateContainers();
        }
        public void SetSize(float2 value)
        {
            _sizeDelta = value;
            UpdateContainers();
        }
        public void SetScale(float value)
        {
            _scale = math.clamp(value, _inputConfig.minScale, _inputConfig.maxScale);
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

        /// <summary>
        /// Регистрирует отрисовщик. Инициализация происходит сразу (drawer создаёт
        /// и прогревает свой пул), первая отрисовка — на ближайшем тике UI.
        /// Порядок регистрации = порядок вызова Draw (нижние слои регистрируй первыми).
        /// </summary>
        public void RegisterDrawer(ITimelineDrawer drawer)
        {
            _drawers.Add(drawer);
            drawer.Initialize(this);
            MarkDirty();
        }

        /// <summary>
        /// Инвалидация. Любое число вызовов в пределах одного кадра схлопывается
        /// в ОДИН Redraw на ближайшем тике планировщика UI Toolkit — драг мыши,
        /// колесо и программный скролл могут дёргать это сколько угодно раз.
        /// </summary>
        public void MarkDirty()
        {
            if (_redrawScheduled) return;
            _redrawScheduled = true;
            Root.schedule.Execute(ExecuteScheduledRedraw);
        }

        private void ExecuteScheduledRedraw()
        {
            _redrawScheduled = false;
            Redraw();
        }

        private void Redraw()
        {
            var viewportLayout = _view.contentViewport.layout;
            if (float.IsNaN(viewportLayout.width) || float.IsNaN(viewportLayout.height))
                return; // layout ещё не рассчитан — дождёмся GeometryChangedEvent

            var context = new TimelineDrawContext(
                new float2(_view.horizontalScroller.value, _view.verticalScroller.value),
                new float2(viewportLayout.width, viewportLayout.height),
                _sizeDelta * _scale,
                _scale);

            for (var i = 0; i < _drawers.Count; i++)
                _drawers[i].Draw(in context);
        }

        private void OnViewportGeometryChanged(GeometryChangedEvent e) => MarkDirty();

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
    }
}