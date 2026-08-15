using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    /// <summary>
    /// Draws timeline items (clips) on top of TimelineSegmentTree:
    ///   pixel viewport -> viewport in frames/lanes -> QueryTimeline -> diff by Id -> pool.
    ///
    /// The visual appearance of a clip is defined by a UXML/USS template (Config.Template) — the drawer
    /// manages only position, size and text; visuals (background, corners, states) are the
    /// artist's responsibility in the asset itself. When the source Version changes, texts and sizes
    /// of all living elements are updated in a single Draw — covering the case "data mutated,
    /// but diff by Id doesn't see it".
    ///
    /// Convention: the tree stores items in FRAMES and LANES, zoom is just a multiplier
    /// when converting to pixels; the index is not rebuilt on zoom.
    ///
    /// Also resolves "click on item": subscribes to BaseTimelineView.Clicked and, for clicks
    /// in the Main area, converts the click's content-space position into frame/lane using its
    /// own config and resolves the item under the cursor via a zero-width point query against
    /// the same tree used for viewport queries — raising ItemClicked(id) for external subscribers.
    ///
    /// Hover/Focus: clips use pickingMode = Position (not Ignore) so the native :hover USS
    /// pseudo-class works out of the box. :focus is driven explicitly through SetItemSelected —
    /// intentionally NOT left to native click-to-focus, because selection state comes from
    /// SelectionService (which can change from other UI, e.g. FrameHierarchy) and must stay in
    /// sync even for items this drawer never directly received a click on.
    /// </summary>
    public sealed class TimelineItemsDrawer : ITimelineDrawer
    {
        private readonly Config _config;
        private readonly ITimelineItemsSource _source;

        private BaseTimelineView _view;
        private VisualElement _layer;
        private TimelineElementPool<ItemElement> _pool;
        private NativeList<int> _queryResults;

        private readonly Dictionary<int, ItemElement> _active = new(); // Id -> living element
        private readonly HashSet<int> _visible = new();
        private readonly List<int> _releaseBuffer = new();

        // ids currently marked as selected, independent of whether they're in _active right now —
        // needed so a pooled element correctly resyncs :focus the moment it becomes visible again
        private readonly HashSet<int> _selectedIds = new();

        private float _lastFrameWidth = -1f;   // touch width/height only on scale change
        private int _lastSourceVersion = -1;   // reread texts/sizes only on data version change

        private readonly Subject<int> _itemClicked = new();
        private readonly Subject<(float frame, int lane)> _emptyAreaClicked = new();
        private readonly Subject<(int[] ids, int deltaFrame, int deltaLane)> _itemsDragged = new();

        private readonly Subject<int> _itemRightClicked = new();
        private readonly Subject<int> _itemLongPressed = new();

        /// <summary> Raised when a click (not a drag) resolves onto a specific item. </summary>
        public IObservable<int> ItemClicked => _itemClicked;
        /// <summary> Raised on a right-click / context-click directly on an item (e.g. delete). </summary>
        public IObservable<int> ItemRightClicked => _itemRightClicked;

        /// <summary> A clip was held still long enough to be a hold rather than a tap or a drag -
        /// the touch way into multi-select mode. Fires for an unselected clip too. </summary>
        public IObservable<int> ItemLongPressed => _itemLongPressed;
        /// <summary> Raised when a click (not a drag) in the Main area resolves onto NOTHING — empty space, at that (frame, lane). </summary>
        public IObservable<(float frame, int lane)> EmptyAreaClicked => _emptyAreaClicked;
        /// <summary>
        /// Raised once, on pointer-up, after dragging one or more already-selected items past a
        /// small pixel threshold (see OnItemPointerDown/Move/Up) — ids is every currently
        /// selected item, deltaFrame/deltaLane the rounded whole-frame/whole-lane offset dragged.
        /// Not raised for a plain click (no movement) on a selected item — that still resolves as
        /// an ordinary ItemClicked, see OnItemPointerUp.
        /// </summary>
        public IObservable<(int[] ids, int deltaFrame, int deltaLane)> ItemsDragged => _itemsDragged;

        private const float DragThresholdPx = 4f;
        private int _dragPointerId = -1;
        private bool _dragging;
        private float2 _dragStartContent;

        // Hold a clip still and the editor enters multi-select mode with it added - the touch
        // counterpart of shift-clicking, since a finger has no modifier key.
        //
        // Two things about this are easy to get wrong and are load-bearing here. The timer is armed
        // BEFORE the "is this clip already selected" gate in OnItemPointerDown: that gate exists to
        // decide whether a DRAG starts, and long-pressing an UNSELECTED clip is precisely the case
        // that has to work. And firing has to suppress the click that is still coming - UI Toolkit
        // raises one regardless of how long the button was held - through BOTH paths, because an
        // already-selected clip resolves its click here (propagation was stopped on pointer-down)
        // while an unselected one resolves it at the view level in OnViewClicked. Miss either and
        // the click toggles straight back off what the hold just selected.
        private readonly float _longPressDelay;
        private readonly float _longPressMoveThreshold;
        private IVisualElementScheduledItem _longPress;
        private int _longPressPointerId = -1;
        private int _longPressId;
        private float2 _longPressStart;
        private bool _longPressConsumed;

        // Optional: invoked whenever an item's Content slot (see ItemElement.Content, "timeline-item-content"
        // in TimelineItem.uxml) needs its custom-painted content refreshed - same trigger as the label text
        // refresh (isNew || sourceChanged), since both represent "this element now stands for different/changed
        // data". Null for timelines that don't need per-item custom content (e.g. LevelTimelineView);
        // AudioTimelineView is the current sole user, for its waveform overlay.
        private readonly Action<VisualElement, int> _onItemContentRefresh;

        public TimelineItemsDrawer(Config config, ITimelineItemsSource source,
            Action<VisualElement, int> onItemContentRefresh = null,
            float longPressDelay = 0.5f, float longPressMoveThreshold = 8f)
        {
            _config = config;
            _source = source;
            _onItemContentRefresh = onItemContentRefresh;
            // Passed in rather than added to Config, which is a serialized struct on EditorSettings:
            // a new field there reads 0 out of every existing asset, and a zero hold delay would
            // fire this on every tap.
            _longPressDelay = longPressDelay;
            _longPressMoveThreshold = longPressMoveThreshold;
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _layer = view.CreateContentLayer("timeline-items-layer");
            _pool = new TimelineElementPool<ItemElement>(CreateElement, _config.warmupCount);
            _queryResults = new NativeList<int>(256, Allocator.Persistent);

            _view.OnClicked.Subscribe(OnViewClicked);

            // The hold's cancels also live on the LAYER, not only on the clip. An UNSELECTED clip
            // never captures the pointer, so a finger that drifts off it stops delivering moves to
            // it entirely - the distance check would never run and the hold would fire on a clip the
            // author had already dragged away from. The layer spans the whole content, so it keeps
            // seeing the gesture for as long as it stays inside the timeline.
            _layer.RegisterCallback<PointerMoveEvent>(OnLayerPointerMove, TrickleDown.TrickleDown);
            _layer.RegisterCallback<PointerUpEvent>(_ => CancelLongPress(), TrickleDown.TrickleDown);
        }

        private void OnLayerPointerMove(PointerMoveEvent e)
        {
            if (_longPressPointerId != e.pointerId) return;
            if (math.length(_layer.WorldToLocal(e.position).ToFloat2() - _longPressStart) < _longPressMoveThreshold) return;
            CancelLongPress();
        }
        public void Dispose()
        {
            _active.Clear();
            if (_queryResults.IsCreated)
                _queryResults.Dispose();
            _itemClicked.Dispose();
            _emptyAreaClicked.Dispose();
            _itemsDragged.Dispose();
            _itemRightClicked.Dispose();
            _itemLongPressed.Dispose();
            CancelLongPress();
        }

        public void Draw(in TimelineDrawContext context)
        {
            var frameWidth = _config.pixelsPerFrame * context.Scale;
            var laneHeight = _config.laneHeight * context.Scale;
            if (frameWidth < 1e-3f || laneHeight < 1e-3f) return;

            var startPad = _view.StartPadFrames;

            // 1) pixel viewport -> viewport in tree units (frames / lanes) - REAL frame space,
            // since the spatial tree is keyed by real frames and knows nothing about StartPadFrames.
            var startFrame = (context.ViewportPosition.x - _config.overscanPx) / frameWidth - startPad;
            var widthFrames = (context.ViewportSize.x + _config.overscanPx * 2f) / frameWidth;
            var startLane = (int)math.floor((context.ViewportPosition.y - _config.overscanPx) / laneHeight) + _view.MinLane;
            var laneCount = (int)math.ceil((context.ViewportSize.y + _config.overscanPx * 2f) / laneHeight) + 1;

            _view.QueryTimeline(new TimelineViewport(startFrame, startLane, widthFrames, laneCount), _queryResults);

            var scaleChanged = !Mathf.Approximately(frameWidth, _lastFrameWidth);
            var sourceChanged = _source.Version != _lastSourceVersion;
            _lastFrameWidth = frameWidth;
            _lastSourceVersion = _source.Version;

            // 2) set of visible Ids
            _visible.Clear();
            for (var i = 0; i < _queryResults.Length; i++)
                _visible.Add(_queryResults[i]);

            // 3) what left the viewport -> to pool
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!_visible.Contains(kv.Key))
                    _releaseBuffer.Add(kv.Key);
            foreach (var id in _releaseBuffer)
            {
                _active[id].Container.SetCheckedPseudoState(false); // a hidden/pooled element shouldn't keep showing :checked
                _pool.Release(_active[id]);
                _active.Remove(id);
            }

            // 4) rent missing + positioning of all visible
            foreach (var id in _visible)
            {
                if (!_source.TryGetItem(id, out var item)) continue; // Id exists in index but no data — skip

                var isNew = !_active.TryGetValue(id, out var element);
                if (isNew)
                {
                    element = _pool.Rent();
                    _active.Add(id, element);

                    // Pooled elements get reused across different ids over time — always resync
                    // :checked on rent, otherwise a reused element could keep showing :checked left
                    // over from whatever id it represented before.
                    element.Container.SetCheckedPseudoState(_selectedIds.Contains(id));
                }
                element.CurrentId = id; // kept in sync every Draw so the drag handlers below always know their current id

                // Position — every Draw, cheap (transform, layout not touched). +startPad shifts
                // from real frame space into content-local pixel space (see BaseTimelineView.StartPadFrames).
                element.style.translate = new Translate((item.StartX + startPad) * frameWidth, (item.Lane - _view.MinLane) * laneHeight);

                // width/height/text INVALIDATE layout — we touch only when there is a reason:
                // new rental, zoom or data version change (geometry/text/bindings mutation)
                if (isNew || scaleChanged || sourceChanged)
                {
                    element.style.width = item.Width * frameWidth;
                    element.style.height = laneHeight;
                }
                if (isNew || sourceChanged)
                {
                    var text = _source.GetItemText(id);
                    if (element.Text.text != text) // don't trigger text regeneration without actual change
                        element.Text.text = text;

                    if (element.Content != null)
                        _onItemContentRefresh?.Invoke(element.Content, id);

                    // Inline override on top of the template's own visuals - StyleKeyword.Null
                    // reverts to whatever the template/USS would otherwise apply (no tint). Which
                    // style property depends on Config.tintBackgroundColor (see its own doc comment) -
                    // a flat-color template (clips) blends into backgroundColor instead, since
                    // unityBackgroundImageTintColor has no visible effect without a real image.
                    var tint = _source.GetItemTint(id);
                    if (_config.tintBackgroundColor)
                        element.Container.style.backgroundColor = tint.HasValue
                            ? new StyleColor(tint.Value)
                            : new StyleColor(StyleKeyword.Null);
                    else
                        element.Container.style.unityBackgroundImageTintColor = tint.HasValue
                            ? new StyleColor(tint.Value)
                            : new StyleColor(StyleKeyword.Null);
                }
            }
        }

        /// <summary>
        /// Marks a timeline item as selected/deselected — drives the :checked USS pseudo-class
        /// (the "selected" highlight) via VisualElement.SetCheckedPseudoState, NOT real panel
        /// focus (:focus was the original approach but conflicts with genuine keyboard/field
        /// focus elsewhere in the UI - see TimelineStyle.uss). Safe to call for items that are
        /// currently virtualized away (not rented right now); the state is remembered and applied
        /// automatically once the item becomes visible again in Draw().
        /// </summary>
        public void SetItemSelected(int id, bool selected)
        {
            if (selected) _selectedIds.Add(id);
            else _selectedIds.Remove(id);

            if (!_active.TryGetValue(id, out var element)) return;
            element.Container.SetCheckedPseudoState(selected);
        }

        // Point-query the same tree used for viewport queries, at the exact frame/lane under
        // the click. Uses zero width (StartX <= frame <= EndX matches exactly the items
        // spanning that frame) and height=1 (Query treats Height==0 as "nothing", see guard
        // in TimelineSegmentTree.Query). Reuses _queryResults — clicks and Draw never overlap
        // on the same call stack (single-threaded UI dispatch), so sharing the buffer is safe.
        private void OnViewClicked(BaseTimelineView.TimelineClickEvent e)
        {
            if (ConsumeLongPress()) return;
            if (e.Area != BaseTimelineView.TimelineArea.Main) return;
            if (!TryContentToFrameLane(e.ContentPosition, out var frame, out var lane)) return;

            _view.QueryTimeline(new TimelineViewport(frame, lane, 0f, 1), _queryResults);
            if (_queryResults.Length == 0)
            {
                // === (new) === клик по пустому месту — ничего не резолвилось под курсором
                _emptyAreaClicked.OnNext((frame, lane));
                return;
            }

            _itemClicked.OnNext(_queryResults[0]);
        }

        /// <summary>
        /// Converts a content-pixel position (BaseTimelineView.TimelineClickEvent.ContentPosition
        /// / BaseTimelineView.ContextMenuClickPosition, Main area) into this drawer's own
        /// (frame, lane) domain units, using its own Config (pixelsPerFrame/laneHeight) and the
        /// view's current Scale/MinLane — the same conversion OnViewClicked uses for empty-area
        /// clicks. Exposed so a context-menu action (e.g. "create object here") can resolve the
        /// saved click position into a frame/lane without duplicating this math.
        /// </summary>
        public bool TryContentToFrameLane(float2 contentPosition, out float frame, out int lane)
        {
            var frameWidth = _config.pixelsPerFrame * _view.Scale;
            var laneHeight = _config.laneHeight * _view.Scale;
            if (frameWidth < 1e-3f || laneHeight < 1e-3f)
            {
                frame = 0f;
                lane = 0;
                return false;
            }

            frame = contentPosition.x / frameWidth - _view.StartPadFrames;
            lane = (int)math.floor(contentPosition.y / laneHeight) + _view.MinLane;
            return true;
        }

        #region Drag (move selected items)

        // Only starts if `element` is already selected (a first click always just selects,
        // matching common editor UX) — captures the pointer on Container and stops propagation
        // so BaseTimelineView's own pan-drag (registered on the ScrollView) doesn't also engage
        // for this gesture. Actual drag-vs-click disambiguation happens in OnItemPointerMove/Up.
        private void OnItemPointerDown(PointerDownEvent e, ItemElement element)
        {
            StartLongPress(e, element);

            if (_dragPointerId != -1) return;
            if (!_selectedIds.Contains(element.CurrentId)) return;

            _dragPointerId = e.pointerId;
            _dragging = false;
            _dragStartContent = _layer.WorldToLocal(e.position).ToFloat2();

            element.Container.CapturePointer(e.pointerId);
            e.StopPropagation();
        }
        private void OnItemPointerMove(PointerMoveEvent e, ItemElement element)
        {
            if (_dragPointerId != e.pointerId) return;

            var current = _layer.WorldToLocal(e.position).ToFloat2();
            var deltaPx = current - _dragStartContent;

            if (!_dragging)
            {
                if (math.length(deltaPx) < DragThresholdPx) return;
                _dragging = true;
            }

            var frameWidth = _config.pixelsPerFrame * _view.Scale;
            var laneHeight = _config.laneHeight * _view.Scale;

            // Cosmetic-only live preview on whichever selected items are currently rented —
            // virtualized-away selected items still move correctly once ItemsDragged commits.
            // allowVerticalDrag/allowHorizontalDrag = false drops that axis entirely so the
            // preview never suggests a move OnItemPointerUp won't actually commit.
            var deltaX = _config.allowHorizontalDrag ? deltaPx.x : 0f;
            var deltaY = _config.allowVerticalDrag ? deltaPx.y : 0f;
            foreach (var id in _selectedIds)
            {
                if (!_active.TryGetValue(id, out var activeElement)) continue;
                if (!_source.TryGetItem(id, out var item)) continue;

                var baseX = (item.StartX + _view.StartPadFrames) * frameWidth;
                var baseY = (item.Lane - _view.MinLane) * laneHeight;
                activeElement.style.translate = new Translate(baseX + deltaX, baseY + deltaY);
            }
        }
        private void OnItemPointerUp(PointerUpEvent e, ItemElement element)
        {
            CancelLongPress();
            if (_dragPointerId != e.pointerId) return;

            if (element.Container.HasPointerCapture(e.pointerId))
                element.Container.ReleasePointer(e.pointerId);

            var wasDragging = _dragging;
            _dragPointerId = -1;
            _dragging = false;

            if (!wasDragging)
            {
                // No movement — an ordinary (re)selection click on an already-selected item.
                // Propagation was stopped in OnItemPointerDown, so the usual view-level click
                // path (OnViewClicked -> tree query -> ItemClicked) never ran for this gesture.
                if (ConsumeLongPress()) return;
                _itemClicked.OnNext(element.CurrentId);
                return;
            }

            var current = _layer.WorldToLocal(e.position).ToFloat2();
            var deltaPx = current - _dragStartContent;

            var frameWidth = _config.pixelsPerFrame * _view.Scale;
            var laneHeight = _config.laneHeight * _view.Scale;
            var deltaFrame = !_config.allowHorizontalDrag || frameWidth < 1e-3f ? 0 : (int)math.round(deltaPx.x / frameWidth);
            var deltaLane = !_config.allowVerticalDrag || laneHeight < 1e-3f ? 0 : (int)math.round(deltaPx.y / laneHeight);

            if (deltaFrame != 0 || deltaLane != 0)
            {
                var ids = new int[_selectedIds.Count];
                _selectedIds.CopyTo(ids);
                _itemsDragged.OnNext((ids, deltaFrame, deltaLane));
            }

            _view.MarkDirty(); // snaps the cosmetic live-preview translate back to the authoritative grid position
        }

        #endregion

        private void StartLongPress(PointerDownEvent e, ItemElement element)
        {
            CancelLongPress();
            _longPressConsumed = false;
            _longPressPointerId = e.pointerId;
            _longPressId = element.CurrentId;
            _longPressStart = _layer.WorldToLocal(e.position).ToFloat2();

            // Scheduled on the LAYER, not on the clip, and re-armed rather than replaced. Clips are
            // pooled and recycled across ids, so a per-clip item would both pile up paused items and
            // outlive the id it captured; the layer is one long-lived element and the id it should
            // fire for is read from a field at fire time.
            if (_longPress == null) _longPress = _layer.schedule.Execute(FireLongPress)
                .StartingIn((long)(_longPressDelay * 1000f));
            else _longPress.ExecuteLater((long)(_longPressDelay * 1000f));
        }
        private void FireLongPress()
        {
            if (_longPressPointerId == -1) return; // cancelled, but this tick's item was already queued
            var id = _longPressId;
            CancelLongPress();

            _longPressConsumed = true;
            _itemLongPressed.OnNext(id);
        }
        private void CancelLongPress()
        {
            _longPress?.Pause();
            _longPressPointerId = -1;
        }
        private bool ConsumeLongPress()
        {
            if (!_longPressConsumed) return false;
            _longPressConsumed = false;
            return true;
        }

        private ItemElement CreateElement()
        {
            var element = new ItemElement(_config.template);
            _layer.Add(element); // in its OWN layer — z-order relative to lines/other layers is fixed

            element.Container.RegisterCallback<PointerDownEvent>(e => OnItemPointerDown(e, element));
            element.Container.RegisterCallback<PointerMoveEvent>(e => OnItemPointerMove(e, element));
            element.Container.RegisterCallback<PointerUpEvent>(e => OnItemPointerUp(e, element));
            // PointerLeave is deliberately not a cancel here either - see LongPressGesture's own
            // header: an ancestor taking pointer capture (the timeline's own pan, a ScrollView's
            // touch scroll) makes a perfectly still finger produce a leave on the element under it.
            element.Container.RegisterCallback<PointerCaptureOutEvent>(_ => CancelLongPress());
            element.Container.RegisterCallback<ContextClickEvent>(e =>
            {
                _itemRightClicked.OnNext(element.CurrentId);
                e.StopPropagation();
            });

            return element;
        }

        /// <summary>
        /// Clip. Visuals come entirely from the UXML template via CloneTree — the template content
        /// is cloned INSIDE this element (not into a separate TemplateContainer), so
        /// the ItemElement itself can be positioned/resized directly, and background/borders/corners
        /// are no longer hardcoded in code — the artist defines them in the template's USS.
        /// Text is found automatically as the first Label in the cloned tree.
        /// </summary>
        private sealed class ItemElement : VisualElement
        {
            /// <summary> Kept in sync every Draw (see TimelineItemsDrawer.Draw) since pooled elements are reused across different ids over time. </summary>
            public int CurrentId;

            public readonly Label Text;

            /// <summary>
            /// The actual visual "skin" of the clip — found by name ("timeline-item-container")
            /// inside the cloned template, or created in the fallback path. :checked is driven
            /// HERE, not on the outer ItemElement, since the background lives on this container
            /// (per the USS) - TimelineItemsDrawer calls SetCheckedPseudoState on Container, not
            /// on the ItemElement itself.
            /// </summary>
            public readonly VisualElement Container;

            /// <summary>
            /// Optional "timeline-item-content" slot from the template (null if the template doesn't
            /// have one, e.g. LocalTimelineView's point marker) - sits behind Text in the visual tree,
            /// so anything drawn here (see TimelineItemsDrawer._onItemContentRefresh) reads as
            /// background content under the label. Owned/populated entirely by the callback; this
            /// drawer never adds children to it itself.
            /// </summary>
            public readonly VisualElement Content;

            public ItemElement(VisualTreeAsset template)
            {
                // "timeline-item" carries the :hover USS rule — applied here regardless of
                // template, since CloneTree clones the template's CONTENT into this element,
                // not its own root class list.
                AddToClassList("timeline-item");

                // Position (not Ignore): needed for the native :hover pseudo-class to work at all,
                // and so click-to-target resolution sees this element. Pan/drag over an
                // UNselected clip still works as a pan (its own PointerDown callbacks — see
                // TimelineItemsDrawer.OnItemPointerDown — no-op and don't StopPropagation unless
                // the clip is already selected, in which case the gesture becomes a drag instead).
                pickingMode = PickingMode.Position;

                usageHints = UsageHints.DynamicTransform;
                style.position = new StyleEnum<Position>(Position.Absolute);
                style.overflow = Overflow.Hidden; // text/content doesn't overflow clip bounds

                if (template != null)
                {
                    template.CloneTree(this);
                    Text = this.Q<Label>("timeline-item-label");
                    Container = this.Q<VisualElement>("timeline-item-container");
                    Content = this.Q<VisualElement>("timeline-item-content");
                }

                // Covers both "no template at all" AND "template doesn't have a
                // timeline-item-container" — either way we need SOME element to own :checked.
                Container ??= CreateFallbackContainer();

                Text ??= CreateFallbackLabel();
            }

            // Triggered only if Template is not set or didn't have a timeline-item-container —
            // so clips aren't invisible/textless while the asset hasn't been created yet.
            private VisualElement CreateFallbackContainer()
            {
                var container = new VisualElement { name = "timeline-item-container" };
                container.style.position = new StyleEnum<Position>(Position.Absolute);
                container.style.left = 0f;
                container.style.top = 0f;
                container.style.right = 0f;
                container.style.bottom = 0f;
                container.style.backgroundColor = new Color(0.3f, 0.55f, 0.9f, 0.85f);
                container.style.borderTopLeftRadius = 3f;
                container.style.borderTopRightRadius = 3f;
                container.style.borderBottomLeftRadius = 3f;
                container.style.borderBottomRightRadius = 3f;
                Add(container);
                return container;
            }
            private Label CreateFallbackLabel()
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.style.position = new StyleEnum<Position>(Position.Absolute);
                label.style.left = 0f;
                label.style.top = 0f;
                label.style.right = 0f;
                label.style.bottom = 0f;
                label.style.overflow = Overflow.Hidden;
                label.style.textOverflow = TextOverflow.Ellipsis;
                label.style.whiteSpace = WhiteSpace.NoWrap;
                label.style.unityTextAlign = TextAnchor.MiddleLeft;
                label.style.paddingLeft = 4f;
                Container.Add(label); // inside the container now, not directly in `this`
                return label;
            }
        }
        
        [Serializable]
        public struct Config
        {
            /// <summary>
            /// UXML template for the clip. Expects a root VisualElement (background/corners/borders —
            /// up to the artist, defined in the template's USS) and one nested Label somewhere
            /// inside the tree — it is found automatically (first Label, Q&lt;Label&gt;()).
            /// null = minimal default visuals (see ItemElement.CreateFallbackVisuals).
            /// </summary>
            public VisualTreeAsset template;
            /// <summary> Width of one frame in pixels at Scale = 1. </summary>
            public float pixelsPerFrame;
            /// <summary> Height of one lane in pixels at Scale = 1. </summary>
            public float laneHeight;
            /// <summary> Overscan beyond viewport bounds in px. </summary>
            public float overscanPx;
            /// <summary> Pool warmup count. </summary>
            public int warmupCount;
            /// <summary> When false, dragging an item never changes its lane - only Frame moves
            /// (both the cosmetic preview and the committed ItemsDragged.deltaLane are forced to
            /// 0). Used by LocalTimelineView, whose lanes are field tracks (Position/Rotation/...)
            /// rather than something a keyframe can be moved between. </summary>
            public bool allowVerticalDrag;
            /// <summary> When false, dragging an item never changes its Frame - only lane moves
            /// (both the cosmetic preview and the committed ItemsDragged.deltaFrame are forced to
            /// 0). Symmetric counterpart to allowVerticalDrag, for a future drawer use case where
            /// only re-laning (not re-timing) should be draggable. </summary>
            public bool allowHorizontalDrag;
            /// <summary> How GetItemTint's color is applied. True - blend into Container's flat
            /// style.backgroundColor (LevelTimelineView/PrefabTimelineView/AudioTimelineView clips:
            /// TimelineItem.uxml's ".timeline-item" class has no background-image, only a flat
            /// background-color, so unityBackgroundImageTintColor would have no visible effect
            /// there). False - style.unityBackgroundImageTintColor (LocalTimelineView/
            /// EventsTimelineView points: TimelinePoint.uxml DOES set a real background-image, and
            /// its own ".timeline-point" USS class already carries a base tint for :checked - an
            /// opaque backgroundColor swap would hide that icon entirely). Either way
            /// StyleKeyword.Null reverts to whatever the template/USS would otherwise apply (no
            /// tint). This is a per-asset ScriptableObject field (EditorSettings) - since it was
            /// added after TimelineItemsDrawerConfig/LocalTimelineItemsDrawerConfig/
            /// EventsTimelineItemsDrawerConfig were already serialized, Unity fills it with the bare
            /// C# default (false) on load rather than re-running Config.Default below, so it must be
            /// set by hand once in the Inspector: TimelineItemsDrawerConfig (clips) -> true,
            /// Local/EventsTimelineItemsDrawerConfig (points) -> leave false. </summary>
            public bool tintBackgroundColor;

            public Config(VisualTreeAsset template)
            {
                this.template = template;
                pixelsPerFrame = 20f;
                laneHeight = 24f;
                overscanPx = 200f;
                warmupCount = 64;
                allowVerticalDrag = true;
                allowHorizontalDrag = true;
                tintBackgroundColor = false;
            }
            public Config(VisualTreeAsset template,
                float pixelsPerFrame, float laneHeight, float overscanPx, int warmupCount)
                : this(template, pixelsPerFrame, laneHeight, overscanPx, warmupCount, true) { }
            public Config(VisualTreeAsset template,
                float pixelsPerFrame, float laneHeight, float overscanPx, int warmupCount, bool allowVerticalDrag)
                : this(template, pixelsPerFrame, laneHeight, overscanPx, warmupCount, allowVerticalDrag, true) { }
            public Config(VisualTreeAsset template, float pixelsPerFrame, float laneHeight, float overscanPx,
                int warmupCount, bool allowVerticalDrag, bool allowHorizontalDrag)
            {
                this.template = template;
                this.pixelsPerFrame = pixelsPerFrame;
                this.laneHeight = laneHeight;
                this.overscanPx = overscanPx;
                this.warmupCount = warmupCount;
                this.allowVerticalDrag = allowVerticalDrag;
                this.allowHorizontalDrag = allowHorizontalDrag;
                tintBackgroundColor = false;
            }

            public static Config Default => new()
            {
                template = null,
                pixelsPerFrame = 20f,
                laneHeight = 24f,
                overscanPx = 200f,
                warmupCount = 64,
                allowVerticalDrag = true,
                allowHorizontalDrag = true,
                // Backs LevelTimelineView/PrefabTimelineView/AudioTimelineView's clip config
                // (TimelineItemsDrawerConfig) - clips have no background-image, see the field's own
                // doc comment. Only applies to a freshly-created/reset asset - see that comment for
                // why the EXISTING serialized TimelineItemsDrawerConfig value needs this set by hand.
                tintBackgroundColor = true,
            };
        }
    }
}