using System;
using BH.Services.GameEditor.Timelines.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    /// <summary>
    /// Курсор времени ("плейхед"): вертикальная линия на всю высоту в главном контейнере
    /// (_view), рисуется ПОВЕРХ предметов, и перетаскиваемая ручка с текстурой в линейке
    /// кадров (_viewHorizontal), рисуется поверх подписей кадров. Оба элемента не пулятся —
    /// курсор один, поэтому это просто два постоянных VisualElement'а.
    ///
    /// Курсор двигается двумя независимыми путями, не мешающими друг другу:
    ///  1) прямой драг за ручку (OnHandlePointer*, собственный picking + capture на handle);
    ///  2) клик/скраб в любом месте линейки кадров — через BaseTimelineView.HorizontalAreaScrubbed
    ///     (эта область больше не панится сама по себе, см. BaseTimelineView.OnMove).
    /// Оба пути сходятся в SetFrame(), так что CurrentFrameChanged стреляет одинаково для обоих.
    ///
    /// Источника данных пока нет (по ТЗ) — CurrentFrame полностью свой, стартует с 42.
    /// SetFrame()/CurrentFrame публичны, чтобы позже подключить внешний источник без
    /// изменения контракта отрисовки.
    ///
    /// Регистрируй ПОСЛЕДНИМ среди дроверов главного и горизонтального контейнеров —
    /// порядок создания слоёв фиксирует z-order, а и линия, и ручка обязаны быть выше
    /// всего остального в своих контейнерах (предметов/линий сетки и подписей кадров
    /// соответственно).
    /// </summary>
    public sealed class TimeArrowDrawer : ITimelineDrawer
    {
        private readonly Config _config;

        private BaseTimelineView _view;
        private VisualElement _line;
        private VisualElement _handle;

        private float _lastContentHeight = -1f; // высоту линии трогаем только при её реальном изменении
        private float _cachedFrameWidth = 20f;  // используется и для драга ручки, и для скраба по линейке

        public int CurrentFrame { get; private set; }

        /// <summary>
        /// Upper bound for SetFrame (lower bound is always 0) - set by the owning view to its
        /// current valid range (GlobalTimelineView: Level.Settings.FrameLength; LocalTimelineView:
        /// EndFrame - StartFrame of the bound object) whenever that range changes. Every path that
        /// moves the cursor (handle drag, ruler scrub, external sync) funnels through SetFrame, so
        /// clamping there means dragging past the edge stops AT the edge instead of visually
        /// overshooting and snapping back on the next external sync tick.
        /// </summary>
        public int MaxFrame { get; set; } = int.MaxValue;

        /// <summary> Нужен BaseTimelineView.Focus() для конвертации кадра в content-пиксели. </summary>
        public float PixelsPerFrame => _config.pixelsPerFrame;

        private readonly Subject<int> _currentFrameChanged = new();

        /// <summary> Стреляет при любом изменении CurrentFrame, независимо от источника (драг ручки или скраб по линейке). </summary>
        public IObservable<int> CurrentFrameChanged => _currentFrameChanged;

        private readonly CompositeDisposable _disposables = new(4);
        
        public TimeArrowDrawer(Config config, int initialFrame)
        {
            _config = config;
            CurrentFrame = initialFrame;
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;

            var lineLayer = view.CreateContentLayer("timeline-arrow-line-layer");
            _line = CreateLine();
            lineLayer.Add(_line);

            var handleLayer = view.CreateHorizontalLayer("timeline-arrow-handle-layer");
            _handle = CreateHandle();
            handleLayer.Add(_handle);

            SetupHandleDrag();

            _view.HorizontalAreaScrubbed.Subscribe(OnHorizontalAreaScrubbed).AddTo(_disposables);
            _currentFrameChanged.AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        public void Draw(in TimelineDrawContext context)
        {
            var frameWidth = _config.pixelsPerFrame * context.Scale;
            if (frameWidth < 1e-3f) return;
            _cachedFrameWidth = frameWidth;

            // +StartPadFrames shifts from real frame space into content-local pixel space, same as
            // TimelineItemsDrawer - keeps the handle from half-clipping past the left edge at frame 0.
            var x = (CurrentFrame + _view.StartPadFrames) * frameWidth;

            _line.style.translate = new Translate(x, 0f);
            var contentHeight = context.ContentSize.y;
            if (!Mathf.Approximately(contentHeight, _lastContentHeight))
            {
                _line.style.height = contentHeight;
                _lastContentHeight = contentHeight;
            }

            // центрируем квадрат ручки на линии
            _handle.style.translate = new Translate(x - _config.handleSizePx * 0.5f, 0f);
        }

        /// <summary> Переносит курсор и сразу переставляет оба элемента (не дожидаясь следующего Draw). </summary>
        public void SetFrame(int frame)
        {
            frame = math.clamp(frame, 0, MaxFrame);
            if (frame == CurrentFrame) return;
            
            CurrentFrame = frame;
            _view.MarkDirty();
            _currentFrameChanged.OnNext(CurrentFrame);
        }

        // Скраб по линейке кадров: content-space X -> кадр. Тот же SetFrame, что и у ручки —
        // единая точка правды, единое событие CurrentFrameChanged для обоих путей.
        private void OnHorizontalAreaScrubbed(float contentX)
        {
            var frame = (int)math.round(contentX / _cachedFrameWidth) - _view.StartPadFrames;
            SetFrame(frame);
        }

        #region Handle drag

        private bool _dragging;
        private float _dragStartPanelX;
        private int _dragStartFrame;

        private void SetupHandleDrag()
        {
            _handle.RegisterCallback<PointerDownEvent>(OnHandlePointerDown);
            _handle.RegisterCallback<PointerMoveEvent>(OnHandlePointerMove);
            _handle.RegisterCallback<PointerUpEvent>(OnHandlePointerUp);
        }

        private void OnHandlePointerDown(PointerDownEvent e)
        {
            _dragging = true;
            
            // handleLayer (_handle.parent) — стабильный полностью растянутый слой: не двигается
            // вместе с ручкой (в отличие от e.localPosition на самой _handle) И WorldToLocal
            // пересчитывает ПОЛНУЮ цепочку трансформаций заново при каждом вызове, поэтому не
            // может протухнуть при реflow предков между PointerDown и PointerMove.
            _dragStartPanelX = _handle.parent.WorldToLocal(e.position).x;
            _dragStartFrame = CurrentFrame;   // вместе с translate ручки во время драга, что дало бы неверную дельту
            _handle.CapturePointer(e.pointerId);

            // критично: иначе PointerDown всплывёт до _viewHorizontal и запустит ещё и скраб линейки
            e.StopPropagation();
        }
        private void OnHandlePointerMove(PointerMoveEvent e)
        {
            if (!_dragging || !_handle.HasPointerCapture(e.pointerId)) return;

            var currentPanelX = _handle.parent.WorldToLocal(e.position).x;
            var deltaPx = currentPanelX - _dragStartPanelX;
            var deltaFrames = (int)math.round(deltaPx / _cachedFrameWidth);
            SetFrame(_dragStartFrame + deltaFrames);
            e.StopPropagation();
        }
        private void OnHandlePointerUp(PointerUpEvent e)
        {
            if (!_dragging) return;
            _dragging = false;
            _handle.ReleasePointer(e.pointerId);
            e.StopPropagation();
        }

        #endregion

        #region Element creation

        private VisualElement CreateLine()
        {
            var line = new VisualElement
            {
                pickingMode = PickingMode.Ignore, // сама линия не интерактивна, тянуть можно только за ручку
                usageHints = UsageHints.DynamicTransform,
            };
            line.style.position = new StyleEnum<Position>(Position.Absolute);

            if (_config.lineTemplate != null)
            {
                _config.lineTemplate.CloneTree(line);
            }
            else
            {
                line.style.width = _config.lineWidthPx;
                line.style.backgroundColor = _config.lineColor;
            }
            return line;
        }

        private VisualElement CreateHandle()
        {
            var handle = new VisualElement
            {
                // единственный элемент во всей системе, которому НУЖЕН picking — это то, за что тащат
                pickingMode = PickingMode.Position,
                usageHints = UsageHints.DynamicTransform,
            };
            handle.style.position = new StyleEnum<Position>(Position.Absolute);
            handle.style.width = _config.handleSizePx;
            handle.style.height = new Length(100, LengthUnit.Percent); // растягиваем на всю высоту линейки кадров

            if (_config.handleTemplate != null)
            {
                _config.handleTemplate.CloneTree(handle);
            }
            else
            {
                handle.style.backgroundColor = _config.handleColor;
            }
            return handle;
        }

        #endregion

        [Serializable]
        public struct Config
        {
            /// <summary> Опциональный UXML-шаблон линии. null = обычная закрашенная линия (lineWidthPx/lineColor). </summary>
            public VisualTreeAsset lineTemplate;
            /// <summary> Опциональный UXML-шаблон ручки (сюда кладётся текстура). null = закрашенный квадрат (handleColor). </summary>
            public VisualTreeAsset handleTemplate;
            /// <summary> Ширина одного кадра в пикселях при Scale = 1. Должна совпадать с остальными дроверами. </summary>
            public float pixelsPerFrame;
            /// <summary> Толщина линии в px (не масштабируется зумом). </summary>
            public float lineWidthPx;
            /// <summary> Цвет линии — используется только если lineTemplate == null. </summary>
            public Color lineColor;
            /// <summary> Размер квадрата ручки в px (не масштабируется зумом). </summary>
            public float handleSizePx;
            /// <summary> Цвет ручки — используется только если handleTemplate == null. </summary>
            public Color handleColor;

            public static Config Default => new()
            {
                lineTemplate = null,
                handleTemplate = null,
                pixelsPerFrame = 20f,
                lineWidthPx = 2f,
                lineColor = new Color(1f, 0.25f, 0.2f, 0.9f),
                handleSizePx = 14f,
                handleColor = new Color(1f, 0.25f, 0.2f, 1f),
            };
        }
    }
}