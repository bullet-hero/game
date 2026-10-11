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
    /// <summary> The playhead: a line over the items plus a draggable handle over the ruler's labels (two
    /// persistent elements). Handle drag and ruler scrub converge in SetFrame. Register LAST. The
    /// constructor floors the start at FrameRules.MinFrame: it is the one path into CurrentFrame that skips
    /// SetFrame's clamp. </summary>
    public sealed class TimeArrowDrawer : ITimelineDrawer
    {
        private readonly Config _config;

        private BaseTimelineView _view;
        private VisualElement _line;
        private VisualElement _handle;
        private VisualElement _frameBar;

        private float _lastContentHeight = -1f; // высоту линии трогаем только при её реальном изменении
        private float _cachedFrameWidth = 20f; // используется и для драга ручки, и для скраба по линейке

        public int CurrentFrame { get; private set; }

        /// <summary> Upper bound for SetFrame (the lower is FrameRules.MinFrame), set by the owning view to
        /// its valid range. Every cursor move funnels through SetFrame, so a drag past the edge stops AT it
        /// instead of overshooting and snapping back. </summary>
        public int MaxFrame { get; set; } = int.MaxValue;

        // A surface with no clock behind it must not show one: Prefab Mode has no live preview
        // (Docs/Editor/PREFAB_MODE.md). Hidden rather than unregistered: the drawer owns its layers.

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

        /// <summary> Reports every handle-drag start (true) and end (false), including a teardown mid-drag.
        /// </summary>
        public Action<bool> DraggingChanged { get; set; }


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
            SetDragging(false);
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

        // For the "clock moved, follow it" direction only: CurrentFrameChanged listeners write
        // PlayData.timeLevel back, which would snap the clock onto the frame grid (Docs/Editor/TIMELINES.md,
        // "Everything showing the playhead").

        /// <summary> Moves the cursor without reporting it as a user edit. </summary>
        public void SetFrameWithoutNotify(int frame)
        {
            frame = math.clamp(frame, FrameRules.MinFrame, MaxFrame);
            if (frame == CurrentFrame) return;

            CurrentFrame = frame;
            // MarkArrowDirty, не MarkDirty: ни один другой дровер от текущего кадра не зависит, а
            // курсор двигается на каждом изменении кадра - см. BaseTimelineView.MarkArrowDirty.
            _view.MarkArrowDirty();
        }

        // Scrubbing the ruler: the same SetFrame as the handle, one CurrentFrameChanged. The cell rule is
        // TimelineItemGeometry.ToFrameCell's: the playhead lands in the cell under the pointer.
        private void OnHorizontalAreaScrubbed(float contentX)
        {
            var frame = TimelineItemGeometry.ToFrameCell(contentX, _cachedFrameWidth, _view.ContentOffsetFrames);
            SetFrame(frame);
        }

        #region Handle drag

        // One drag belongs to ONE pointer: a second finger grazing the handle used to rewrite the start
        // point. The handle can also lose capture whole when a pinch takes both fingers
        // (BaseTimelineView.CapturePinchPointers), so PointerUp may never arrive.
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

            SetDragging(true);
            _dragPointerId = e.pointerId;

            // handleLayer (_handle.parent) is a stable stretched layer that does not move with the handle,
            // and WorldToLocal recomputes the whole transform chain per call, so it cannot go stale on an
            // ancestor reflow.
            _dragStartPanelX = _handle.parent.WorldToLocal(e.position).x;
            _dragStartFrame = CurrentFrame; // вместе с translate ручки во время драга, что дало бы неверную дельту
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
            SetDragging(false);
            _dragPointerId = -1;
            if (_handle.HasPointerCapture(e.pointerId)) _handle.ReleasePointer(e.pointerId);
            e.StopPropagation();
        }

        private void OnHandlePointerCaptureOut(PointerCaptureOutEvent e)
        {
            if (e.pointerId != _dragPointerId) return;
            SetDragging(false);
            _dragPointerId = -1;
        }

        private void SetDragging(bool value)
        {
            if (_dragging == value) return;
            _dragging = value;
            DraggingChanged?.Invoke(value);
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

            // Serialized Configs predate these two fields and read them as 0/transparent; falling back on
            // the handle's own look keeps the bar visible, and an explicit asset value still wins.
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
                if (color.a <= 0f)
                    color = new Color(_config.handleColor.r, _config.handleColor.g,
                        _config.handleColor.b, Config.Default.frameBarColor.a);
                bar.style.backgroundColor = color;
            }

            return bar;
        }

        private VisualElement CreateHandle()
        {
            var handle = new VisualElement
            {
                // единственный элемент во всей системе, которому НУЖЕН picking - это то, за что тащат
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

            /// <summary> Цвет линии - используется только если lineTemplate == null. </summary>
            public Color lineColor;

            /// <summary> Размер квадрата ручки в px (не масштабируется зумом). </summary>
            public float handleSizePx;

            /// <summary> Цвет ручки - используется только если handleTemplate == null. </summary>
            public Color handleColor;

            /// <summary> Опциональный UXML-шаблон полосы текущего кадра. null = закрашенная полоса
            /// (frameBarHeightPx/frameBarColor). </summary>
            public VisualTreeAsset frameBarTemplate;

            /// <summary> Толщина полосы текущего кадра в px. Её ДЛИНА не настраивается - это всегда
            /// ровно один кадр, поэтому она и масштабируется зумом. </summary>
            public float frameBarHeightPx;

            /// <summary> Цвет полосы - используется только если frameBarTemplate == null. </summary>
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