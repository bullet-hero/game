using System;
using BH.Services.GameEditor.Timelines.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using BH.SDK.Rules;
using BH.Shared.Utils;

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
    /// The cursor starts on FrameRules.MinFrame - the timeline's first frame - and the constructor
    /// floors whatever it is handed, because that assignment is the one path into CurrentFrame that
    /// does NOT go through SetFrame and therefore misses its clamp. A frame below the origin
    /// reaches TimeTextFormatter through BaseTimelineView's readout, which refuses it outright.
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
        private VisualElement _frameBar;

        private float _lastContentHeight = -1f; // высоту линии трогаем только при её реальном изменении
        private float _cachedFrameWidth = 20f;  // используется и для драга ручки, и для скраба по линейке

        public int CurrentFrame { get; private set; }

        /// <summary>
        /// Upper bound for SetFrame (the lower bound is always FrameRules.MinFrame) - set by the owning view to its
        /// current valid range (LevelTimelineView: Level.Settings.FrameDuration; LocalTimelineView:
        /// the FrameDuration of the bound object) whenever that range changes. Every path that
        /// moves the cursor (handle drag, ruler scrub, external sync) funnels through SetFrame, so
        /// clamping there means dragging past the edge stops AT the edge instead of visually
        /// overshooting and snapping back on the next external sync tick.
        /// </summary>
        public int MaxFrame { get; set; } = int.MaxValue;

        // A SURFACE WITH NO CLOCK BEHIND IT MUST NOT SHOW ONE, and Prefab Mode is that surface: it
        // has no live preview at all (PrefabTimelineView's header), so both frame<->clock
        // conversions in LocalTimelineView already refuse to run there. Left drawn, the playhead was
        // a handle that scrubbed nothing. Hidden rather than unregistered, because the drawer owns
        // its layers and the mode is entered and left constantly.

        /// <summary> Whether the playhead is drawn at all - the line, the handle and the frame bar
        /// together. CurrentFrame keeps moving while it is off. </summary>
        public bool Visible
        {
            get => _visible;
            set
            {
                if (_visible == value) return;
                _visible = value;
                ApplyVisibility();
            }
        }

        private bool _visible = true;

        /// <summary> Нужен BaseTimelineView.Focus() для конвертации кадра в content-пиксели. </summary>
        public float PixelsPerFrame => _config.pixelsPerFrame;

        private readonly Subject<int> _currentFrameChanged = new();

        /// <summary> Стреляет при любом изменении CurrentFrame, независимо от источника (драг ручки или скраб по линейке). </summary>
        public IObservable<int> CurrentFrameChanged => _currentFrameChanged;

        private readonly CompositeDisposable _disposables = new(4);
        
        public TimeArrowDrawer(Config config, int initialFrame)
        {
            _config = config;
            CurrentFrame = FrameUtils.ClampFrame(initialFrame);
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;

            var lineLayer = view.CreateContentLayer("timeline-arrow-line-layer");
            _line = CreateLine();
            lineLayer.Add(_line);

            // The bar goes in BEFORE the handle: sibling order is z-order in the same layer, and the
            // handle is the part that gets grabbed, so it has to stay on top of the cell it marks.
            var handleLayer = view.CreateHorizontalLayer("timeline-arrow-handle-layer");
            _frameBar = CreateFrameBar();
            handleLayer.Add(_frameBar);
            _handle = CreateHandle();
            handleLayer.Add(_handle);

            ApplyVisibility();

            SetupHandleDrag();

            _view.HorizontalAreaScrubbed.Subscribe(OnHorizontalAreaScrubbed).AddTo(_disposables);
            _currentFrameChanged.AddTo(_disposables);
        }

        // Initialize may run after the owner has already set Visible, so this is called from there
        // too rather than only from the setter.
        private void ApplyVisibility()
        {
            if (_line == null) return;

            var display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
            _line.style.display = display;
            _handle.style.display = display;
            _frameBar.style.display = display;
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
            var x = (CurrentFrame + _view.ContentOffsetFrames) * frameWidth;

            _line.style.translate = new Translate(x, 0f);
            var contentHeight = context.ContentSize.y;
            if (!Mathf.Approximately(contentHeight, _lastContentHeight))
            {
                _line.style.height = contentHeight;
                _lastContentHeight = contentHeight;
            }

            // центрируем квадрат ручки на линии
            _handle.style.translate = new Translate(x - _config.handleSizePx * 0.5f, 0f);

            // The bar spans the CELL, not the boundary: it starts where the line sits and runs one
            // frame to the right, so its width is the only thing here that scales with zoom - at any
            // zoom it covers exactly the frame being played, the way a video editor shows one frame.
            _frameBar.style.translate = new Translate(x, 0f);
            _frameBar.style.width = frameWidth;
        }

        /// <summary> Переносит курсор и сразу переставляет оба элемента (не дожидаясь следующего Draw). </summary>
        public void SetFrame(int frame)
        {
            var previous = CurrentFrame;
            SetFrameWithoutNotify(frame);
            if (CurrentFrame != previous) _currentFrameChanged.OnNext(CurrentFrame);
        }

        // For the "the clock moved, follow it" direction only, and it is not a nicety: the listeners
        // of CurrentFrameChanged write PlayData.timeLevel back as frame/framerate, so a cursor moved
        // BY the clock would snap the clock onto the frame grid ~30 times a second, throwing away the
        // sub-frame remainder every time. That made the level clock run ~15% slower than real time,
        // which the audio then chased with a hard re-seek every ~17 frames (heard as a stutter) -
        // same shape as UI Toolkit's own SetValueWithoutNotify, and for the same reason.

        /// <summary> Moves the cursor without reporting it as a user edit. </summary>
        public void SetFrameWithoutNotify(int frame)
        {
            frame = math.clamp(frame, FrameRules.MinFrame, MaxFrame);
            if (frame == CurrentFrame) return;

            CurrentFrame = frame;
            // MarkArrowDirty, не MarkDirty: ни один другой дровер от текущего кадра не зависит, а
            // курсор двигается на каждом изменении кадра — см. BaseTimelineView.MarkArrowDirty.
            _view.MarkArrowDirty();
        }

        // Scrubbing the ruler: content-space X -> frame. The same SetFrame the handle takes, so
        // there is one source of truth and one CurrentFrameChanged for both paths. The cell rule is
        // TimelineItemGeometry.ToFrameCell's - the playhead has to land in the cell the pointer is
        // over, since that is the cell it then draws its own bar across.
        private void OnHorizontalAreaScrubbed(float contentX)
        {
            var frame = TimelineItemGeometry.ToFrameCell(contentX, _cachedFrameWidth, _view.ContentOffsetFrames);
            SetFrame(frame);
        }

        #region Handle drag

        // Один драг принадлежит одному указателю, и на телефоне это не формальность: второй палец,
        // задевший ручку (она узкая, а пинч таймлайна начинается где угодно), переписывал стартовую
        // точку первому - плейхед прыгал на дельту, которой автор не делал. Захват же ручка может
        // потерять целиком: таймлайн забирает оба пальца себе, когда начинается пинч
        // (BaseTimelineView.CapturePinchPointers), и тогда PointerUp сюда уже не придёт вовсе.
        private bool _dragging;
        private int _dragPointerId = -1;
        private float _dragStartPanelX;
        private int _dragStartFrame;

        private void SetupHandleDrag()
        {
            _handle.RegisterCallback<PointerDownEvent>(OnHandlePointerDown);
            _handle.RegisterCallback<PointerMoveEvent>(OnHandlePointerMove);
            _handle.RegisterCallback<PointerUpEvent>(OnHandlePointerUp);
            _handle.RegisterCallback<PointerCaptureOutEvent>(OnHandlePointerCaptureOut);
        }

        private void OnHandlePointerDown(PointerDownEvent e)
        {
            if (_dragging) return;

            _dragging = true;
            _dragPointerId = e.pointerId;
            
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
            if (!_dragging || e.pointerId != _dragPointerId) return;
            if (!_handle.HasPointerCapture(e.pointerId)) return;

            var currentPanelX = _handle.parent.WorldToLocal(e.position).x;
            var deltaPx = currentPanelX - _dragStartPanelX;
            var deltaFrames = (int)math.round(deltaPx / _cachedFrameWidth);
            SetFrame(_dragStartFrame + deltaFrames);
            e.StopPropagation();
        }
        private void OnHandlePointerUp(PointerUpEvent e)
        {
            if (!_dragging || e.pointerId != _dragPointerId) return;
            _dragging = false;
            _dragPointerId = -1;
            if (_handle.HasPointerCapture(e.pointerId)) _handle.ReleasePointer(e.pointerId);
            e.StopPropagation();
        }
        private void OnHandlePointerCaptureOut(PointerCaptureOutEvent e)
        {
            if (e.pointerId != _dragPointerId) return;
            _dragging = false;
            _dragPointerId = -1;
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

        // Sits at the bottom of the frame ruler rather than filling it: the ruler already carries the
        // frame numbers, and a full-height block behind them would fight with the handle for the eye.
        private VisualElement CreateFrameBar()
        {
            var bar = new VisualElement
            {
                pickingMode = PickingMode.Ignore, // the ruler underneath still has to take scrubs
                usageHints = UsageHints.DynamicTransform,
            };
            bar.style.position = new StyleEnum<Position>(Position.Absolute);
            bar.style.bottom = 0f;

            // Every serialized Config predates these two fields and deserializes them as 0/transparent,
            // which would leave the bar invisible on every existing settings asset. Falling back on
            // the handle's own look instead of on nothing means the feature works before anyone opens
            // the asset, and an explicit value there still wins.
            bar.style.height = _config.frameBarHeightPx > 0f
                ? _config.frameBarHeightPx
                : Config.Default.frameBarHeightPx;

            if (_config.frameBarTemplate != null)
            {
                _config.frameBarTemplate.CloneTree(bar);
            }
            else
            {
                var color = _config.frameBarColor;
                if (color.a <= 0f) color = new Color(_config.handleColor.r, _config.handleColor.g,
                    _config.handleColor.b, Config.Default.frameBarColor.a);
                bar.style.backgroundColor = color;
            }
            return bar;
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

            /// <summary> Опциональный UXML-шаблон полосы текущего кадра. null = закрашенная полоса
            /// (frameBarHeightPx/frameBarColor). </summary>
            public VisualTreeAsset frameBarTemplate;
            /// <summary> Толщина полосы текущего кадра в px. Её ДЛИНА не настраивается — это всегда
            /// ровно один кадр, поэтому она и масштабируется зумом. </summary>
            public float frameBarHeightPx;
            /// <summary> Цвет полосы — используется только если frameBarTemplate == null. </summary>
            public Color frameBarColor;

            // A freshly created/reset asset gets these; an EXISTING serialized config keeps whatever
            // it has, so the two new fields read as 0/transparent until the asset is touched - set
            // them by hand there, same caveat as TimelineItemsDrawerConfig's tintBackgroundColor.
            public static Config Default => new()
            {
                lineTemplate = null,
                handleTemplate = null,
                pixelsPerFrame = 20f,
                lineWidthPx = 2f,
                lineColor = new Color(1f, 0.25f, 0.2f, 0.9f),
                handleSizePx = 14f,
                handleColor = new Color(1f, 0.25f, 0.2f, 1f),
                frameBarTemplate = null,
                frameBarHeightPx = 4f,
                frameBarColor = new Color(1f, 0.25f, 0.2f, 0.55f),
            };
        }
    }
}