using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Models;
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
    /// The visual appearance of a clip is defined by a UXML/USS template (Config.Template) - the drawer
    /// manages only position, size and text; visuals (background, corners, states) are the
    /// artist's responsibility in the asset itself. When the source Version changes, texts and sizes
    /// of all living elements are updated in a single Draw - covering the case "data mutated,
    /// but diff by Id doesn't see it".
    ///
    /// Convention: the tree stores items in FRAMES and LANES, zoom is just a multiplier
    /// when converting to pixels; the index is not rebuilt on zoom.
    ///
    /// Also resolves "click on item": subscribes to BaseTimelineView.Clicked and, for clicks
    /// in the Main area, converts the click's content-space position into frame/lane using its
    /// own config and resolves the item under the cursor via a zero-width point query against
    /// the same tree used for viewport queries - raising ItemClicked(id) for external subscribers.
    ///
    /// Hover/Focus: clips use pickingMode = Position (not Ignore) so the native :hover USS
    /// pseudo-class works out of the box. :focus is driven explicitly through SetItemSelected -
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
        private TimelineItemsMesh _mesh;
        private TimelineElementPool<ItemElement> _pool;
        private NativeList<int> _queryResults;

        // The hit stack under one click, ordered, plus the distances it is ordered by. Reused
        // between clicks for _queryResults' own reason - clicks and Draw never overlap on one
        // call stack, UI dispatch being single-threaded.
        private readonly List<int> _hitCandidates = new(8);
        private readonly List<float> _hitDistances = new(8);
        private readonly List<float> _hitLefts = new(8);
        private readonly List<float> _hitWidths = new(8);

        /// <summary> Which of the items under one point the next click at it resolves to. </summary>
        private readonly TimelinePickCycle _pickCycle = new();

        private readonly Dictionary<int, ItemElement> _active = new(); // Id -> living element
        private readonly HashSet<int> _visible = new();
        private readonly HashSet<int> _needElement = new(); // subset of _visible drawn as elements
        private readonly List<int> _releaseBuffer = new();

        // Every visible item's resolved geometry, in the order TimelineOcclusion sorted it, plus
        // the ids that sweep found nothing would show. Fields rather than locals: a Draw runs on
        // every scroll step and these are one entry per clip in the viewport.
        private readonly List<TimelineOcclusionItem> _occlusionBuffer = new(256);
        private readonly HashSet<int> _culled = new();

        // ids currently marked as selected, independent of whether they're in _active right now -
        // needed so a pooled element correctly resyncs :focus the moment it becomes visible again
        private readonly HashSet<int> _selectedIds = new();

        private float _lastFrameWidth = -1f; // touch width/height only on scale change
        private int _lastSourceVersion = -1; // reread texts/sizes only on data version change

        // Content-space X of the viewport's left edge, as of the last Draw. Kept so a gesture
        // preview can re-resolve a sliding label (see TimelineItemGeometry.ResolveLabelOffsetPx)
        // without asking the view for its scroller: a drag never scrolls - panning is its own
        // gesture on the ScrollView - so the value cannot go stale while one is running.
        private float _viewportLeftPx;

        private readonly Subject<int> _itemClicked = new();
        private readonly Subject<int> _itemDoubleClicked = new();
        private readonly Subject<(float frame, int lane)> _emptyAreaClicked = new();
        private readonly Subject<(int[] ids, int deltaFrame, int deltaLane)> _itemsDragged = new();

        /// <summary> Raised when a click (not a drag) resolves onto a specific item. </summary>
        public IObservable<int> ItemClicked => _itemClicked;

        /// <summary> Raised on the SECOND click of a pair landing on the same item inside
        /// DoubleClickSeconds. Always preceded by the first click's own ItemClicked - a double
        /// click here adds a meaning to a press rather than replacing one. </summary>
        public IObservable<int> ItemDoubleClicked => _itemDoubleClicked;

        /// <summary> Raised when a click (not a drag) in the Main area resolves onto NOTHING - empty space, at that (frame, lane). </summary>
        public IObservable<(float frame, int lane)> EmptyAreaClicked => _emptyAreaClicked;

        /// <summary>
        /// Raised once, on pointer-up, after dragging one or more already-selected items past a
        /// small pixel threshold (see OnItemPointerDown/Move/Up) - ids is every currently
        /// selected item, deltaFrame/deltaLane the rounded whole-frame/whole-lane offset dragged.
        /// Not raised for a plain click (no movement) on a selected item - that still resolves as
        /// an ordinary ItemClicked, see OnItemPointerUp.
        /// </summary>
        public IObservable<(int[] ids, int deltaFrame, int deltaLane)> ItemsDragged => _itemsDragged;

        private readonly Subject<(int id, TimelineItemEdge edge, int deltaFrame)> _itemEdgeDragged = new();
        private readonly Subject<(int[] ids, int deltaFrame)> _itemsSlipped = new();
        private readonly Subject<(int id, int frame)> _itemCut = new();

        /// <summary> Edges, grabbed within edgeHandlePx of a clip's own edge: the span itself is
        /// being resized by deltaFrame. </summary>
        public IObservable<(int id, TimelineItemEdge edge, int deltaFrame)> ItemEdgeDragged => _itemEdgeDragged;

        /// <summary> Edges, grabbed by the body: the span stays where it is and its CONTENT moves
        /// deltaFrame inside it. </summary>
        public IObservable<(int[] ids, int deltaFrame)> ItemsSlipped => _itemsSlipped;

        /// <summary> Scissors: cut this clip at that frame. </summary>
        public IObservable<(int id, int frame)> ItemCut => _itemCut;

        // Which tool a gesture on this timeline performs. Pushed in by the owning view from
        // TimelineToolModeService.Resolve(SupportedModes) - the drawer never reads the service, so
        // a timeline that cannot honour a mode simply never sees it.
        public TimelineToolMode ToolMode { get; set; } = TimelineToolMode.Selection;

        // Per-ITEM veto on Edges/Scissors, for a timeline whose items are not all the same kind of
        // thing. SupportedModes answers that per TIMELINE, which is enough while every item on it
        // has (or lacks) a span - and stops being enough on the Events timeline, where one lane
        // holds beat segments with a real span and the other twenty-five hold keyframe points one
        // frame wide. Resizing a point is meaningless, so a vetoed item falls back to Selection.
        //
        // A delegate rather than a Config field, like GestureStarted/SnapFrame next to it: Config is
        // a serialized struct on EditorSettings, and a new field there reads back as 0/null out of
        // every existing asset. Null here means every item allows them, which is what four of the
        // five timelines want.

        /// <summary> Item id -&gt; may Edges/Scissors act on it. Null = yes, for every item. </summary>
        public Func<int, bool> SpanToolsAllowed { get; set; }

        /// <summary> Item id -&gt; an extra USS class for that item's container, or null. Lets one
        /// drawer render two kinds of item (a point lane and a clip lane) without a second template
        /// and a second pool. </summary>
        public Func<int, string> ItemClass { get; set; }

        // A POINT item is one frame wide in the tree and would therefore be drawn one frame wide in
        // pixels - sub-pixel and unclickable zoomed out, stretched zoomed in. Pinning its screen
        // width breaks that tie without touching the tree: frames stay the unit of every query,
        // snap and drag delta, pixels become the unit of the marker itself (TimelineItemGeometry).
        // The hit test is padded by the same number, so what is drawn is exactly what is clickable.
        //
        // Two members rather than one "id -> width" delegate: the hit test has to know the padding
        // BEFORE it knows which item it hit. Properties rather than Config fields, like
        // SpanToolsAllowed/ItemClass above - Config is a serialized struct on EditorSettings and a
        // new field there reads back as 0 out of every existing asset.

        /// <summary> On-screen width of a point item, in pixels, whatever the zoom. 0 = off, every
        /// item is sized in frame space. </summary>
        public float PointWidthPx { get; set; }

        /// <summary> Item id -&gt; is this item a point. Null = every item is one (when
        /// PointWidthPx &gt; 0), which is what a timeline holding nothing but keyframes wants. </summary>
        public Func<int, bool> IsPointItem { get; set; }

        /// <summary> Optional snapping hooks installed by the owning view. Null = raw frames. They
        /// take the DESIRED result and hand back the frame to actually use, so preview and commit
        /// cannot disagree. </summary>
        public Func<float, int> SnapFrame { get; set; }

        /// <summary> (desiredStart, durationFrames) -> start frame to use. Both edges of the moved
        /// span compete for the magnet. </summary>
        public Func<float, int, int> SnapSpanStart { get; set; }

        /// <summary> Raised once when a gesture on a clip begins, before any movement. The owning
        /// view rebuilds its snap candidates here - collecting them per pointer-move would walk
        /// every clip in the level at pointer rate. </summary>
        public Action GestureStarted { get; set; }

        // ASKED ONCE PER GESTURE, for the same reason GestureStarted exists: the answer is a walk
        // of the object hierarchy, and it cannot change while one drag is in flight. The drawer
        // itself knows nothing about parents - it only has to draw a clip that moves although it
        // was never selected.

        /// <summary> The unselected clips this drag moves anyway - a parent's children, which the
        /// commit carries (OpLevelObjectMove). Null = a drag moves the selection and nothing else.
        /// </summary>
        public Func<IReadOnlyList<int>> CollectCarriedItems { get; set; }

        private readonly List<int> _carriedIds = new();

        // See TimelineItemsMesh' header for the whole reason. This particular number is the
        // narrowest clip that is still worth an element: it is Config's own default edgeHandlePx,
        // i.e. exactly the width at which a clip stops having a body to grab between its two trim
        // handles - below it there is no gesture left to lose, and no hover worth showing.

        /// <summary> Narrowest clip drawn as a real VisualElement rather than in the mesh. </summary>
        private const float MinElementWidthPx = 8f;

        /// <summary> Narrowest clip that still gets a label. Not a Config field: how many pixels a
        /// glyph needs is not a per-timeline decision, and a new field on that serialized struct
        /// reads back as 0 out of every existing asset - i.e. as "always show", which is the
        /// behaviour being fixed. </summary>
        private const float MinLabelWidthPx = 24f;

        // A SECOND MEANING ON A PRESS THE GESTURES ALREADY OWN, which is why it is resolved from
        // the clicks rather than from a UI Toolkit event: an item's pointer-down starts a drag
        // (or a trim, or a cut) and stops propagation, so no ClickEvent - let alone a repeated
        // one - ever reaches the element. Both click paths report through RaiseItemClicked, since
        // a clip too narrow for an element of its own is clicked through the view's tree query
        // instead and has to be double-clickable on the same terms.
        //
        // Selection only: Edges and Scissors act on the clip under the cursor, so a second press
        // there is a second edit and must not also mean something else.
        //
        // A class constant, like MinElementWidthPx and MinLabelWidthPx beside it - Config is a
        // serialized struct on EditorSettings and a new field there reads back as 0 out of every
        // existing asset, i.e. as "no click is ever a double one".
        private const float DoubleClickSeconds = 0.35f;
        private int _lastClickedId = -1;
        private float _lastClickTime = float.NegativeInfinity;

        private const float DragThresholdPx = 4f;
        private int _dragPointerId = -1;
        private bool _dragging;
        private float2 _dragStartContent;

        // Latched at pointer-down. A mode switch mid-gesture (a shortcut, a click on another tab's
        // button) must not retarget a drag that is already running.
        private TimelineToolMode _dragMode = TimelineToolMode.Selection;
        private TimelineItemEdge _dragEdge = TimelineItemEdge.None;
        private int _dragItemId = -1;

        private readonly float _edgeHandlePx;

        // Passed in beside the edge handle and for the same reason it is - see that field. Zero
        // is a legal value and means "engage as soon as the pointer enters the band", which is
        // what the selection box asks for; a clip drag wants the wait.
        private readonly float _edgeScrollDelaySeconds;

        /// <summary> Where the dragging pointer last was, in WORLD space - the one space an
        /// autoscroll does not move under it. </summary>
        private Vector2 _dragPointerWorld;

        // An item here has NO hold gesture, and that is a decision rather than an omission. A clip is
        // a drag target first - moved, trimmed, slipped, cut - and a finger resting on one before
        // it starts to move is the beginning of a drag, not a separate command. The hold used to
        // enter multi-select mode, then briefly opened a context menu; both fought the gesture the
        // author actually came for, and both had to swallow the click that follows a hold to avoid
        // undoing themselves. Multi-select is entered from the viewport's own menu instead, and the
        // hierarchy - where a row is not draggable - still has its own hold.

        // Optional: invoked whenever an item's Content slot (see ItemElement.Content, "timeline-item-content"
        // in TimelineItem.uxml) needs its custom-painted content refreshed - same trigger as the label text
        // refresh (isNew || sourceChanged), since both represent "this element now stands for different/changed
        // data". Null for timelines that don't need per-item custom content (e.g. LevelTimelineView);
        // AudioTimelineView is the current sole user, for its waveform overlay.
        private readonly Action<VisualElement, int> _onItemContentRefresh;

        public TimelineItemsDrawer(Config config, ITimelineItemsSource source,
            Action<VisualElement, int> onItemContentRefresh = null, float edgeHandlePx = 8f,
            float edgeScrollDelaySeconds = 0.3f)
        {
            _config = config;
            _source = source;
            _onItemContentRefresh = onItemContentRefresh;
            _edgeScrollDelaySeconds = edgeScrollDelaySeconds;
            // Passed in rather than added to Config, which is a serialized struct on EditorSettings:
            // a new field there reads 0 out of every existing asset, and a zero edge handle turns the
            // whole clip into an edge, leaving no body to slip by.
            _edgeHandlePx = edgeHandlePx;
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;

            // Registration order is z-order: the mesh holds everything small, so it belongs UNDER
            // the elements, which are what the author is looking at and grabbing.
            _mesh = new TimelineItemsMesh();
            view.CreateContentLayer("timeline-items-mesh-layer").Add(_mesh);
            _layer = view.CreateContentLayer("timeline-items-layer");
            _pool = new TimelineElementPool<ItemElement>(CreateElement, _config.warmupCount);
            _queryResults = new NativeList<int>(256, Allocator.Persistent);

            _view.OnClicked.Subscribe(OnViewClicked);
        }

        public void Dispose()
        {
            _active.Clear();
            if (_queryResults.IsCreated)
                _queryResults.Dispose();
            _itemClicked.Dispose();
            _itemDoubleClicked.Dispose();
            _emptyAreaClicked.Dispose();
            _itemsDragged.Dispose();
            _itemEdgeDragged.Dispose();
            _itemsSlipped.Dispose();
            _itemCut.Dispose();
        }

        /// <summary>
        /// See ITimelineDrawer.ReleaseAll. A GESTURE IN FLIGHT OWNS ITS ELEMENTS, so this declines
        /// while one is running - a drag cannot be in flight on a timeline nobody can see, but the
        /// poll that calls this and the gesture do not share a thread of reasoning and the cost of
        /// the guard is one bool.
        /// </summary>
        public void ReleaseAll()
        {
            if (_dragging) return;

            foreach (var kv in _active)
            {
                kv.Value.Container.SetCheckedPseudoState(false);
                _pool.Release(kv.Value);
            }

            _active.Clear();
            _needElement.Clear();
            _visible.Clear();
            _culled.Clear();
            _occlusionBuffer.Clear();
            _pool.DetachAllFree();

            // The mesh layer holds its own copy of last draw's rectangles, and it is not a pool.
            _mesh.BeginFrame();
            _mesh.EndFrame();

            // EVERY DIFF THIS DRAWER KEEPS IS NOW AGAINST A STATE THAT NO LONGER EXISTS. The next
            // Draw rents fresh elements and must write width, height, text and tint onto all of
            // them rather than deciding from "the scale did not move" that they already say it.
            // _selectedIds is NOT cleared - it is selection, not geometry, and nothing about it
            // stopped being true.
            _lastFrameWidth = -1f;
            _lastSourceVersion = -1;
        }

        public void Draw(in TimelineDrawContext context)
        {
            var frameWidth = _config.pixelsPerFrame * context.Scale;
            var laneHeight = _config.laneHeight;
            if (frameWidth < 1e-3f || laneHeight < 1e-3f) return;

            var startPad = _view.ContentOffsetFrames;
            _viewportLeftPx = context.ViewportPosition.x;

            // 1) pixel viewport -> viewport in tree units (frames / lanes) - REAL frame space,
            // since the spatial tree is keyed by real frames and knows nothing about StartPadFrames.
            var startFrame = (context.ViewportPosition.x - _config.overscanPx) / frameWidth - startPad;
            var widthFrames = (context.ViewportSize.x + _config.overscanPx * 2f) / frameWidth;
            var startLane = (int)math.floor((context.ViewportPosition.y - _config.overscanPx) / laneHeight) +
                            _view.MinLane;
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

            // 3) resolve every visible item's geometry ONCE, then decide which of them nothing
            // would show (TimelineOcclusion - the whole reason is in that file's header). The
            // buffer is a field rather than a local for BaseTimelineView._rebuildBuffer's own
            // reason: this runs on every scroll step, over every clip in the viewport.
            _occlusionBuffer.Clear();

            foreach (var id in _visible)
            {
                if (!_source.TryGetItem(id, out var item)) continue; // Id exists in index but no data - skip

                var isPoint = IsPoint(id);
                var widthPx = TimelineItemGeometry.ResolveWidthPx(item.Width, frameWidth,
                    isPoint ? PointWidthPx : 0f);
                var leftPx = TimelineItemGeometry.ResolveLeftPx(item.StartX, item.Width, frameWidth,
                    startPad, widthPx);

                _occlusionBuffer.Add(new TimelineOcclusionItem
                {
                    Id = id,
                    Lane = item.Lane,
                    LeftPx = leftPx,
                    RightPx = leftPx + widthPx,
                    IsElement = NeedsElement(id, isPoint, widthPx),
                    Pinned = _selectedIds.Contains(id) || IsGestured(id),
                    Occludes = !isPoint,
                });
            }

            // An AUDIO timeline skips the sweep entirely: its clips paint a waveform into their own
            // content slot, so one covering another would still have to be drawn, and it has two
            // lanes to save anything on. The sort is then the only thing it would buy.
            if (_onItemContentRefresh == null)
                TimelineOcclusion.Cull(_occlusionBuffer, _culled);
            else
                _culled.Clear();

            // 4) draw what is left: small clips into the mesh, the rest as real elements. In the
            // sweep's order, which is what gives the mesh's quad order a meaning it did not have.
            _needElement.Clear();
            _mesh.BeginFrame();

            for (var i = 0; i < _occlusionBuffer.Count; i++)
            {
                var occlusion = _occlusionBuffer[i];
                var id = occlusion.Id;
                if (_culled.Contains(id)) continue;

                var isPointItem = !occlusion.Occludes;
                var itemLeftPx = occlusion.LeftPx;
                var itemWidthPx = occlusion.RightPx - occlusion.LeftPx;
                var itemTopPx = (occlusion.Lane - _view.MinLane) * laneHeight;

                if (!occlusion.IsElement)
                {
                    _mesh.AddQuad(itemLeftPx, itemTopPx, itemWidthPx, laneHeight, ResolveTint(id));
                    continue;
                }

                _needElement.Add(id);
                var isNew = !_active.TryGetValue(id, out var element);
                if (isNew)
                {
                    element = _pool.Rent();
                    _active.Add(id, element);

                    // Pooled elements get reused across different ids over time - always resync
                    // :checked on rent, otherwise a reused element could keep showing :checked left
                    // over from whatever id it represented before.
                    element.Container.SetCheckedPseudoState(_selectedIds.Contains(id));
                }

                element.CurrentId =
                    id; // kept in sync every Draw so the drag handlers below always know their current id

                // Position - every Draw, cheap (transform, layout not touched). +startPad shifts
                // from real frame space into content-local pixel space (see BaseTimelineView.StartPadFrames).
                element.style.translate = new Translate(itemLeftPx, itemTopPx);

                ApplyLabelOffset(element, isPointItem, itemLeftPx, itemWidthPx);
                var showsLabel = ApplyLabelVisibility(element, isPointItem, itemWidthPx);
                if (showsLabel && (isNew || sourceChanged || element.TextStale))
                {
                    var text = _source.GetItemText(id);
                    if (element.Text.text != text) // don't trigger text regeneration without actual change
                        element.Text.text = text;
                    element.TextStale = false;
                }

                // width/height/text INVALIDATE layout - we touch only when there is a reason:
                // new rental, zoom or data version change (geometry/text/bindings mutation)
                if (isNew || scaleChanged || sourceChanged)
                {
                    element.style.width = itemWidthPx;
                    element.style.height = laneHeight;
                }

                // SELECTION IS A REASON TO RETINT, and it is the only one that is not a data
                // change: SetItemSelected marks the view dirty but bumps no version, so without
                // this the item would keep the colour it had before it was picked. Compared
                // against what was last WRITTEN rather than recomputed every frame - the tint is
                // an inline style write, which is what the two guards around it exist to avoid.
                var selected = _selectedIds.Contains(id);

                if (isNew || sourceChanged || element.TintedSelected != selected)
                {
                    var itemClass = ItemClass?.Invoke(id);
                    if (element.AppliedClass != itemClass)
                    {
                        if (!string.IsNullOrEmpty(element.AppliedClass))
                            element.Container.RemoveFromClassList(element.AppliedClass);
                        if (!string.IsNullOrEmpty(itemClass))
                            element.Container.AddToClassList(itemClass);
                        element.AppliedClass = itemClass;
                    }

                    if (element.Content != null)
                        _onItemContentRefresh?.Invoke(element.Content, id);

                    // Inline override on top of the template's own visuals - StyleKeyword.Null
                    // reverts to whatever the template/USS would otherwise apply (no tint). Which
                    // style property depends on Config.tintBackgroundColor (see its own doc comment) -
                    // a flat-color template (clips) blends into backgroundColor instead, since
                    // unityBackgroundImageTintColor has no visible effect without a real image.
                    var tint = ResolveTint(id);

                    // A SELECTED POINT DRAWS ITS COLOUR INVERTED, and only a point: the tint of a
                    // point lands on the icon, where it paints over `.timeline-point:checked` -
                    // the inline write beats the USS rule, so a tinted point had no way left to
                    // say it was selected. A CLIP tints its own background and shows selection
                    // with a border instead, which nothing here outranks, so its colour stays the
                    // one the author gave it. `tintBackgroundColor` is exactly that distinction
                    // and is why no second config field was added for this.
                    if (tint.HasValue && selected && !_config.tintBackgroundColor)
                        tint = SelectionTint.Invert(tint.Value);

                    if (_config.tintBackgroundColor)
                        element.Container.style.backgroundColor = tint.HasValue
                            ? new StyleColor(tint.Value)
                            : new StyleColor(StyleKeyword.Null);
                    else
                        element.Container.style.unityBackgroundImageTintColor = tint.HasValue
                            ? new StyleColor(tint.Value)
                            : new StyleColor(StyleKeyword.Null);

                    element.TintedSelected = selected;
                }
            }

            _mesh.EndFrame();

            // 5) whatever no longer needs an element of its own -> back to the pool. It runs AFTER
            // the draw pass rather than before it, because "does this id need an element" is no
            // longer answerable from the viewport query alone: a clip that merely got too small is
            // still visible, and one the sweep culled is still in the query's answer - both have to
            // give their element up, and neither is missing from _visible to say so.
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!_needElement.Contains(kv.Key) && !IsGestured(kv.Key))
                    _releaseBuffer.Add(kv.Key);
            foreach (var id in _releaseBuffer)
            {
                _active[id].Container
                    .SetCheckedPseudoState(false); // a hidden/pooled element shouldn't keep showing :checked
                _pool.Release(_active[id]);
                _active.Remove(id);
            }

            // A DRAW WRITES EVERY RENTED ELEMENT'S TRANSFORM FROM THE MODEL, so it undoes the
            // gesture's own preview - and a redraw arriving mid-gesture is ordinary rather than
            // rare: a viewport drag EXECUTES an operation at pointer-down (GizmosInputService adds
            // the first keyframe), LevelEditor.AnyApplied rebuilds every timeline, and the item
            // snapped back to where it started for exactly one frame until the next pointer move
            // repainted it. That is the blink, on clips and on keyframe points alike - one surface,
            // one defect. Reapplying here rather than teaching Draw about the preview keeps the
            // gesture the only thing that knows what it looks like.
            RefreshDragPreview();
        }

        // Is this id part of the gesture in flight - what may not be recycled while it runs. The
        // viewport query answers from an item's MODEL lane, which a drag does not move, so dragging
        // a clip far enough up released its element and left the preview with nothing to draw on:
        // the clip stopped rendering while the pointer still held it. Only ids that already HAVE an
        // element are kept (this is asked from the release pass), so a big selection cannot inflate
        // the element count - what was on screen when the gesture started stays on screen.
        private bool IsGestured(int id)
        {
            if (!_dragging) return false;
            return id == _dragItemId || _selectedIds.Contains(id) || _carriedIds.Contains(id);
        }

        // ALPHA IS NOT A FEATURE OF A TIMELINE ITEM, and this is the one place that decides it. A
        // half-transparent clip lets whatever is behind it show through, which on a lane holding a
        // thousand overlapping clips is not a colour anyone authored - and it is what would make
        // TimelineOcclusion unsound, since a covering clip would stop hiding the one underneath.
        // Every source's tint is therefore taken for its RGB and drawn opaque, whatever alpha it
        // carried: EditorSettings' prefab tint, a fold's warm cast (TimelineCollapseTint), an
        // Events marker's authored colour. SelectionTint.Invert answers opaque for the same reason.

        /// <summary> The colour item <paramref name="id"/> draws in, always fully opaque. Null =
        /// no tint at all, i.e. whatever the template and USS would apply. </summary>
        private Color? ResolveTint(int id)
        {
            var tint = _source.GetItemTint(id);
            if (!tint.HasValue) return null;

            var color = tint.Value;
            color.a = 1f;
            return color;
        }

        // A clip that cannot be read, hovered or grabbed does not need an element of its own - the
        // mesh layer draws it for nothing. Everything the author can actually act on keeps one, so
        // :hover, :checked, the label and every gesture are exactly what they were.

        /// <summary> Is this item drawn as a real VisualElement rather than into the mesh. </summary>
        private bool NeedsElement(int id, bool isPoint, float widthPx)
        {
            // A point marker is an ICON (TimelinePoint.uxml's background-image), and the mesh draws
            // flat rectangles - so a keyframe lane is untouched by any of this.
            if (isPoint) return true;

            // An audio clip's waveform is painted into a real element's Content slot.
            if (_onItemContentRefresh != null) return true;

            // A selected clip is always an element: that is what lets the mesh have no notion of
            // selection at all, and what keeps a drag preview writing to something that exists.
            return _selectedIds.Contains(id) || widthPx >= MinElementWidthPx;
        }

        // Only written when it actually moved: on an ordinary timeline nearly every clip fits on
        // screen and therefore sits at offset 0 forever, and Draw runs on every scroll step over
        // every visible clip - so the compare is what keeps a pan from touching hundreds of inline
        // styles per frame to write the number they already hold. NaN on a freshly rented element
        // (see ItemElement.LabelOffsetPx) makes the first write unconditional, since a pooled
        // element carries the previous id's offset.

        /// <summary> Slides a clip's label to the left edge of whatever is visible of that clip. </summary>
        private void ApplyLabelOffset(ItemElement element, bool isPoint, float leftPx, float widthPx)
        {
            // A point is pinned to a handful of pixels and its template carries no label at all
            // (TimelinePoint.uxml) - there is nothing to slide, and sliding it would only jitter
            // the fallback label by the marker's own width as it crosses the left edge.
            var offset = isPoint
                ? 0f
                : TimelineItemGeometry.ResolveLabelOffsetPx(leftPx, widthPx, _viewportLeftPx);
            if (element.LabelOffsetPx.Equals(offset)) return;

            element.LabelOffsetPx = offset;
            element.Text.style.translate = new Translate(offset, 0f);
        }

        // A clip narrower than a few glyphs cannot show its name whatever the font, and the label
        // is not merely unreadable there - it is the single most expensive thing on the element.
        // Hiding it takes the text mesh, the shaping and (through TextStale) the per-item string
        // build out of exactly the case that produces thousands of clips at once: an author zoomed
        // out far enough to survey a whole level. `display` invalidates layout, so the flag is
        // written only when it actually flips.

        /// <summary> Shows a clip's label only where there is room for one. Returns whether it is
        /// shown, i.e. whether writing text to it is worth anything. </summary>
        private bool ApplyLabelVisibility(ItemElement element, bool isPoint, float widthPx)
        {
            var shows = !isPoint && widthPx >= MinLabelWidthPx;
            if (element.LabelShown == shows) return shows;

            element.LabelShown = shows;
            element.Text.style.display = shows ? DisplayStyle.Flex : DisplayStyle.None;
            // Its text went unwritten for as long as it was hidden - and an id it stood for in the
            // meantime may have changed - so the next Draw has to write it whatever the diff says.
            if (shows) element.TextStale = true;
            return shows;
        }

        /// <summary>
        /// Marks a timeline item as selected/deselected - drives the :checked USS pseudo-class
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

            // Selection decides whether an item is drawn as an element at all (see NeedsElement),
            // so it needs a redraw even when nothing is rented for it right now. MarkDirty collapses
            // into one scheduled pass, so selecting a thousand items still costs one.
            _view.MarkDirty();

            if (!_active.TryGetValue(id, out var element)) return;
            element.Container.SetCheckedPseudoState(selected);
        }

        // Point-query the same tree used for viewport queries, at the exact frame/lane under
        // the click. Uses zero width (StartX <= frame <= EndX matches exactly the items
        // spanning that frame) and height=1 (Query treats Height==0 as "nothing", see guard
        // in TimelineSegmentTree.Query). Reuses _queryResults - clicks and Draw never overlap
        // on the same call stack (single-threaded UI dispatch), so sharing the buffer is safe.
        private void OnViewClicked(BaseTimelineView.TimelineClickEvent e)
        {
            if (e.Area != BaseTimelineView.TimelineArea.Main) return;
            if (!TryContentToFrameLane(e.ContentPosition, out var frame, out var lane)) return;

            // THE CLICK WALKS, the context menu does not - see TryResolveItemAt. A miss forgets
            // the walk on its own (TimelinePickCycle.TryResolve), so there is nothing to clear
            // here.
            if (!TryResolveItemAt(e.ContentPosition, lane, out var itemId))
            {
                // a click on empty space - nothing resolved under the cursor
                _emptyAreaClicked.OnNext((frame, lane));
                return;
            }

            RaiseItemClicked(itemId);
        }

        // The same point-query OnViewClicked runs, exposed so the view can ask "was there an item
        // under that press" WITHOUT the item having to report it itself. A per-element event would
        // race the view's own press handling - two different UI Toolkit event families, no defined
        // order between them - and the loser opens its menu over the winner's.

        /// <summary> The topmost item at a content-pixel position, if any. Does NOT walk the
        /// stack: a menu is opened once and is not a repeated click. </summary>
        public bool TryGetItemAt(float2 contentPosition, out int itemId)
        {
            itemId = 0;
            if (!TryContentToFrameLane(contentPosition, out _, out var lane)) return false;
            if (!TryCollectItemsAt(contentPosition, lane, _hitCandidates)) return false;

            itemId = _hitCandidates[0];
            return true;
        }

        // CLICKING THE SAME POINT AGAIN GOES ONE DEEPER, exactly as it does in the viewport
        // (Models/SelectionData). Two clips sharing an effective layer share a row, and zoomed
        // out several keyframe markers cover one another - "nearest centre wins" answered with
        // one of them and the rest were unreachable by clicking at all.

        /// <summary> The item this click resolves to, walking the stack under the cursor. </summary>
        private bool TryResolveItemAt(float2 contentPosition, int lane, out int itemId)
        {
            if (!TryCollectItemsAt(contentPosition, lane, _hitCandidates))
            {
                _pickCycle.Forget();
                itemId = 0;
                return false;
            }

            return _pickCycle.TryResolve(contentPosition, _hitCandidates, out itemId);
        }

        // The query reaches half a point's width around the clicked frame (nothing pinned - nothing
        // added, the old zero-width point query), and every candidate is then measured against the
        // box it is actually DRAWN in: the widened query only offers more candidates, it never
        // resolves a click onto something the author cannot see under the cursor.
        //
        // THE ORDER IS DETERMINISTIC AND THAT IS LOAD-BEARING: the walk is an index into this
        // list, so two clicks that produce the same items in a different order would step onto a
        // different one while reading as the same stack. Nearest centre first, since that is the
        // one the author is likeliest to have meant and the answer a single click gave before.
        //
        // A TIE GOES TO WHAT IS DRAWN ON TOP, in TimelineOcclusion's own order (narrower above
        // wider, then the later left edge, then the higher id) - never to the lower id, which is
        // the one drawn UNDER. Two clips with the exact same span tie on distance, and the lower id
        // won: the occlusion sweep culls that one and shows the other, so the click selected a clip
        // the author could not see. That is every materialized child anchored across its
        // placement - a nested template's content inside Prefab Mode above all - where clicking
        // the child selected the placement every time.

        /// <summary> Every item drawn under this point, nearest centre first, the topmost first
        /// among equals. </summary>
        private bool TryCollectItemsAt(float2 contentPosition, int lane, List<int> into)
        {
            into.Clear();
            _hitDistances.Clear();
            _hitLefts.Clear();
            _hitWidths.Clear();

            var frameWidth = _config.pixelsPerFrame * _view.Scale;
            if (frameWidth < 1e-3f) return false;

            var frame = contentPosition.x / frameWidth - _view.ContentOffsetFrames;
            var tolerance = TimelineItemGeometry.ResolveHitToleranceFrames(PointWidthPx, frameWidth);

            _view.QueryTimeline(new TimelineViewport(frame - tolerance, lane, tolerance * 2f, 1), _queryResults);

            for (var i = 0; i < _queryResults.Length; i++)
            {
                var id = _queryResults[i];
                if (!_source.TryGetItem(id, out var item)) continue;

                var widthPx = ResolveWidthPx(id, item, frameWidth);
                var leftPx = TimelineItemGeometry.ResolveLeftPx(item.StartX, item.Width, frameWidth,
                    _view.ContentOffsetFrames, widthPx);
                if (!TimelineItemGeometry.TryGetDistanceToCenter(contentPosition.x, leftPx, widthPx, out var distance))
                    continue;

                into.Add(id);
                _hitDistances.Add(distance);
                _hitLefts.Add(leftPx);
                _hitWidths.Add(widthPx);
            }

            if (into.Count == 0) return false;

            // Insertion sort over all four lists at once: a hit stack is a handful of items, and a
            // Comparison<int> closing over the distances would allocate on every click.
            for (var i = 1; i < into.Count; i++)
            {
                var id = into[i];
                var distance = _hitDistances[i];
                var left = _hitLefts[i];
                var width = _hitWidths[i];
                var j = i - 1;

                while (j >= 0 && ComesAfter(into, j, id, distance, left, width))
                {
                    into[j + 1] = into[j];
                    _hitDistances[j + 1] = _hitDistances[j];
                    _hitLefts[j + 1] = _hitLefts[j];
                    _hitWidths[j + 1] = _hitWidths[j];
                    j--;
                }

                into[j + 1] = id;
                _hitDistances[j + 1] = distance;
                _hitLefts[j + 1] = left;
                _hitWidths[j + 1] = width;
            }

            return true;
        }

        // Whether hit j belongs AFTER the given one: farther from the click, or equally far and
        // drawn beneath it (see TimelineOcclusion.Compare - ascending there is bottom to top).
        private bool ComesAfter(List<int> into, int j, int id, float distance, float left, float width)
        {
            if (!_hitDistances[j].Equals(distance)) return _hitDistances[j] > distance;
            if (!_hitWidths[j].Equals(width)) return _hitWidths[j] > width;
            if (!_hitLefts[j].Equals(left)) return _hitLefts[j] < left;
            return into[j] < id;
        }

        // Nothing to refresh until the drag has actually started (the threshold), and nothing to
        // refresh it ON if the element was recycled under us - IsGestured keeps the dragged item
        // rented, but a carried child whose element was never rented is not something to assume.
        // Two callers: the edge-scroll ticker (the content moved under a pointer that did not) and
        // the end of Draw (the model position was just written over the preview).
        private void RefreshDragPreview()
        {
            if (_dragPointerId == -1 || _dragItemId < 0) return;
            if (!_active.TryGetValue(_dragItemId, out var element)) return;

            UpdateDrag(element);
        }

        private float ResolveWidthPx(int id, in TimelineItem item, float frameWidth)
            => TimelineItemGeometry.ResolveWidthPx(item.Width, frameWidth, IsPoint(id) ? PointWidthPx : 0f);

        private bool IsPoint(int id) => PointWidthPx > 0f && (IsPointItem == null || IsPointItem(id));

        /// <summary>
        /// Converts a content-pixel position (BaseTimelineView.TimelineClickEvent.ContentPosition
        /// / BaseTimelineView.ContextMenuClickPosition, Main area) into this drawer's own
        /// (frame, lane) domain units, using its own Config (pixelsPerFrame/laneHeight) and the
        /// view's current Scale/MinLane - the same conversion OnViewClicked uses for empty-area
        /// clicks. Exposed so a context-menu action (e.g. "create object here") can resolve the
        /// saved click position into a frame/lane without duplicating this math.
        /// </summary>
        public bool TryContentToFrameLane(float2 contentPosition, out float frame, out int lane)
        {
            var frameWidth = _config.pixelsPerFrame * _view.Scale;
            var laneHeight = _config.laneHeight;
            if (frameWidth < 1e-3f || laneHeight < 1e-3f)
            {
                frame = 0f;
                lane = 0;
                return false;
            }

            frame = contentPosition.x / frameWidth - _view.ContentOffsetFrames;
            lane = (int)math.floor(contentPosition.y / laneHeight) + _view.MinLane;
            return true;
        }

        #region Drag (move selected items)

        // Only starts if `element` is already selected (a first click always just selects,
        // matching common editor UX) - captures the pointer on Container and stops propagation
        // so BaseTimelineView's own pan-drag (registered on the ScrollView) doesn't also engage
        // for this gesture. Actual drag-vs-click disambiguation happens in OnItemPointerMove/Up.
        // Time.realtimeSinceStartup rather than the event's own timestamp: the two click paths
        // arrive from different UI Toolkit event families, and only one of them has an event to
        // read a timestamp off at all by the time the click is resolved.
        private void RaiseItemClicked(int itemId)
        {
            var now = Time.realtimeSinceStartup;
            var doubled = ToolMode == TimelineToolMode.Selection && itemId == _lastClickedId
                                                                 && now - _lastClickTime <= DoubleClickSeconds;

            _itemClicked.OnNext(itemId);

            if (doubled)
            {
                // Consumed, so a third click starts a new pair rather than reporting a second
                // double click off the same middle press.
                _lastClickedId = -1;
                _lastClickTime = float.NegativeInfinity;
                _itemDoubleClicked.OnNext(itemId);
                return;
            }

            _lastClickedId = itemId;
            _lastClickTime = now;
        }

        private void OnItemPointerDown(PointerDownEvent e, ItemElement element)
        {
            if (_dragPointerId != -1) return;

            // THE DRAWER STANDS DOWN FOR THE MARQUEE, and this line has to stay ABOVE everything
            // below it. A press on a clip is captured and its propagation stopped a few lines down,
            // so a box started on top of a clip would never reach BaseTimelineView's own gesture -
            // and the failure reads as "the marquee sometimes does not start", since it would still
            // work over empty space. Returning here instead of adding a second TrickleDown listener
            // is what keeps one press owned by exactly one state machine.
            if (ToolMode == TimelineToolMode.Marquee) return;

            _dragMode = ToolMode;
            _dragItemId = element.CurrentId;

            // An item that carries no span cannot be trimmed or cut, so those tools degrade to
            // Selection on it rather than being refused - the author keeps click-to-select on every
            // lane whichever tool happens to be active. Resolved here, at pointer-down, for the same
            // reason _dragMode is latched here: the gesture must not change what it targets midway.
            if (_dragMode != TimelineToolMode.Selection && SpanToolsAllowed != null &&
                !SpanToolsAllowed(element.CurrentId))
                _dragMode = TimelineToolMode.Selection;

            // Selection is the only tool that requires the clip to be selected first (a first click
            // just selects, which is what makes click-to-select possible at all). Edges and Scissors
            // act on whatever is under the cursor: a click has no second job in those modes, so the
            // rule would only cost the author a click.
            if (_dragMode == TimelineToolMode.Selection && !_selectedIds.Contains(element.CurrentId))
            {
                _dragItemId = -1;
                return;
            }

            _dragEdge = _dragMode == TimelineToolMode.Edges
                ? TimelineDragMath.ResolveEdge(element.Container.WorldToLocal(e.position).x,
                    element.Container.resolvedStyle.width, _edgeHandlePx)
                : TimelineItemEdge.None;

            _dragPointerId = e.pointerId;
            _dragging = false;
            _dragStartContent = _layer.WorldToLocal(e.position).ToFloat2();
            _dragPointerWorld = e.position;

            _carriedIds.Clear();
            if (_dragMode == TimelineToolMode.Selection && CollectCarriedItems != null)
            {
                var carried = CollectCarriedItems.Invoke();
                if (carried != null) _carriedIds.AddRange(carried);
            }

            GestureStarted?.Invoke();

            element.Container.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        private void OnItemPointerMove(PointerMoveEvent e, ItemElement element)
        {
            if (_dragPointerId != e.pointerId) return;

            _dragPointerWorld = e.position;
            _view.UpdateEdgeScroll(e.position);

            UpdateDrag(element);
        }

        // THE PREVIEW IS RECOMPUTED FROM THE POINTER, not accumulated from the deltas, which is
        // what lets an autoscroll re-run it with no event behind it: the view moves the content
        // under a pointer that has not moved, and _layer.WorldToLocal answers differently for the
        // same screen position the moment it does.
        private void UpdateDrag(ItemElement element)
        {
            var current = _layer.WorldToLocal(_dragPointerWorld).ToFloat2();
            var deltaPx = current - _dragStartContent;

            if (!_dragging)
            {
                if (math.length(deltaPx) < DragThresholdPx) return;
                _dragging = true;

                // ARMED HERE RATHER THAN AT POINTER-DOWN, and the two windows are why: the edge
                // scroll waits EdgeScrollDelaySeconds (0.3) and a double click is allowed to take
                // DoubleClickSeconds (0.35), so a second press held inside the band near an edge
                // used to start the view travelling before the click could land. Nothing then
                // stopped it - UpdateDrag recomputes its delta through _layer.WorldToLocal, so a
                // moving layer grows the delta under a pointer that never moved, crosses the
                // threshold on its own and commits a lane change, while the click it was supposed
                // to be never fired. Waiting for the threshold makes those states exclusive: a
                // gesture is either still a click or already a drag, and only a drag can scroll.
                //
                // THE DELAY STILL EARNS ITS KEEP after the move: a clip dragged to within a
                // finger's width of the edge and dropped there is an ordinary edit, and without
                // the wait every one of those would send the view travelling first. The refresh is
                // this drawer's own preview - only it knows what the dragged item should look like
                // once the content has moved.
                _view.BeginEdgeScroll(_dragPointerWorld, _edgeScrollDelaySeconds, RefreshDragPreview);
            }

            var frameWidth = _config.pixelsPerFrame * _view.Scale;
            var laneHeight = _config.laneHeight;

            switch (_dragMode)
            {
                case TimelineToolMode.Edges when _dragEdge != TimelineItemEdge.None:
                    PreviewEdge(element, deltaPx.x, frameWidth);
                    return;
                case TimelineToolMode.Edges:
                    PreviewSlip(element, deltaPx.x);
                    return;
                case TimelineToolMode.Scissors:
                    return; // a cut has no drag of its own
            }

            // Cosmetic-only live preview on whichever selected items are currently rented -
            // virtualized-away selected items still move correctly once ItemsDragged commits.
            // allowVerticalDrag/allowHorizontalDrag = false drops that axis entirely so the
            // preview never suggests a move OnItemPointerUp won't actually commit.
            var deltaFrame = ResolveMoveDeltaFrame(deltaPx.x, frameWidth);
            var deltaX = _config.allowHorizontalDrag ? deltaFrame * frameWidth : 0f;
            var deltaY = _config.allowVerticalDrag ? deltaPx.y : 0f;
            foreach (var id in _selectedIds)
                PreviewMoved(id, deltaX, deltaY, frameWidth, laneHeight);

            // A carried child moves on BOTH axes although the commit writes neither of its fields:
            // its span is shifted by the operation, and its lane is its EFFECTIVE layer, which
            // follows the parent's on its own (LayerMath.GetGlobalLayer).
            foreach (var id in _carriedIds)
                PreviewMoved(id, deltaX, deltaY, frameWidth, laneHeight);
        }

        private void PreviewMoved(int id, float deltaX, float deltaY, float frameWidth, float laneHeight)
        {
            if (!_active.TryGetValue(id, out var activeElement)) return;
            if (!_source.TryGetItem(id, out var item)) return;

            var baseWidthPx = ResolveWidthPx(id, item, frameWidth);
            var baseX = TimelineItemGeometry.ResolveLeftPx(item.StartX, item.Width, frameWidth,
                _view.ContentOffsetFrames, baseWidthPx);
            var baseY = (item.Lane - _view.MinLane) * laneHeight;
            activeElement.style.translate = new Translate(baseX + deltaX, baseY + deltaY);
            ApplyLabelOffset(activeElement, IsPoint(id), baseX + deltaX, baseWidthPx);
        }

        // The move preview is drawn at the SNAPPED delta rather than at the raw pointer offset, so
        // the clip visibly latches onto whatever it will commit to. Both edges of the dragged clip
        // compete for the magnet (SnapSpanStart), and the whole selection then takes that one
        // delta - snapping each clip on its own would collapse the spacing the author gave them,
        // the same reason LayerMath.FindFreeLayerOffset moves a paste as one block.
        private int ResolveMoveDeltaFrame(float deltaPxX, float frameWidth)
        {
            if (!_config.allowHorizontalDrag || frameWidth < 1e-3f) return 0;

            var raw = deltaPxX / frameWidth;
            if (SnapSpanStart == null || _dragItemId < 0 || !_source.TryGetItem(_dragItemId, out var item))
                return (int)math.round(raw);

            var duration = (int)math.round(item.Width);
            return SnapSpanStart(item.StartX + raw, duration) - (int)math.round(item.StartX);
        }

        private int ResolveEdgeDeltaFrame(float deltaPxX, float frameWidth)
        {
            if (frameWidth < 1e-3f || _dragItemId < 0 || !_source.TryGetItem(_dragItemId, out var item))
                return 0;

            var raw = deltaPxX / frameWidth;
            var edgeFrame = _dragEdge == TimelineItemEdge.Start ? item.StartX : item.EndX;
            if (SnapFrame == null) return (int)math.round(raw);

            return SnapFrame(edgeFrame + raw) - (int)math.round(edgeFrame);
        }

        // Resizing is the one preview that cannot be transform-only: a clip's length IS its width,
        // and there is no honest way to show a shorter clip by translating it. It costs a layout
        // pass on ONE element while a gesture is running, which is why Draw's own width writes stay
        // gated behind "did the scale or the data actually change".
        private void PreviewEdge(ItemElement element, float deltaPxX, float frameWidth)
        {
            if (!_source.TryGetItem(_dragItemId, out var item)) return;

            var deltaFrame = ResolveEdgeDeltaFrame(deltaPxX, frameWidth);
            var startFrame = item.StartX;
            var widthFrames = item.Width;

            if (_dragEdge == TimelineItemEdge.Start)
            {
                deltaFrame = (int)math.min(deltaFrame, widthFrames - 1);
                startFrame += deltaFrame;
                widthFrames -= deltaFrame;
            }
            else widthFrames = math.max(1f, widthFrames + deltaFrame);

            var leftPx = (startFrame + _view.ContentOffsetFrames) * frameWidth;
            var widthPx = widthFrames * frameWidth;

            element.style.translate = new Translate(leftPx, (item.Lane - _view.MinLane) * (_config.laneHeight));
            element.style.width = widthPx;
            ApplyLabelOffset(element, false, leftPx, widthPx);
        }

        // Slip moves nothing the timeline draws - the span stays exactly where it is by definition,
        // so translating the clip would show a move that never happens. What DOES move is what the
        // clip holds, so the inner content slot is offset instead: transform-only, clipped by the
        // container, and a no-op for a clip whose template has no content of its own.
        private void PreviewSlip(ItemElement element, float deltaPxX)
        {
            if (element.Content == null) return;
            element.Content.style.translate = new Translate(deltaPxX, 0f);
        }

        private void OnItemPointerUp(PointerUpEvent e, ItemElement element)
        {
            if (_dragPointerId != e.pointerId) return;

            if (element.Container.HasPointerCapture(e.pointerId))
                element.Container.ReleasePointer(e.pointerId);

            var wasDragging = _dragging;
            _dragPointerId = -1;
            _dragging = false;

            ClearGesturePreview(element);

            var current = _layer.WorldToLocal(e.position).ToFloat2();
            var deltaPx = current - _dragStartContent;
            var frameWidth = _config.pixelsPerFrame * _view.Scale;
            var laneHeight = _config.laneHeight;

            if (_dragMode == TimelineToolMode.Scissors)
            {
                // A cut is a click, so the same no-movement gate a selection click passes has to
                // hold - a finger that drifted is not a cut.
                if (!wasDragging && TryContentToFrameLane(current, out var frame, out _))
                    _itemCut.OnNext((_dragItemId, SnapFrame?.Invoke(frame) ?? (int)math.round(frame)));

                EndGesture();
                _view.MarkDirty();
                return;
            }

            if (!wasDragging)
            {
                // No movement - an ordinary (re)selection click on an already-selected item.
                // Propagation was stopped in OnItemPointerDown, so the usual view-level click
                // path (OnViewClicked -> tree query -> ItemClicked) never ran for this gesture.
                var clickedId = _dragItemId;
                EndGesture();
                RaiseItemClicked(clickedId);
                return;
            }

            switch (_dragMode)
            {
                case TimelineToolMode.Edges when _dragEdge != TimelineItemEdge.None:
                {
                    var deltaEdge = ResolveEdgeDeltaFrame(deltaPx.x, frameWidth);
                    if (deltaEdge != 0) _itemEdgeDragged.OnNext((_dragItemId, _dragEdge, deltaEdge));
                    break;
                }
                case TimelineToolMode.Edges:
                {
                    // The slip acts on the clip under the cursor only, matching Scissors - slipping
                    // five clips because they happened to still be selected is not what a drag on
                    // one of them reads as.
                    var deltaSlip = frameWidth < 1e-3f ? 0 : (int)math.round(deltaPx.x / frameWidth);
                    if (deltaSlip != 0) _itemsSlipped.OnNext((new[] { _dragItemId }, deltaSlip));
                    break;
                }
                default:
                {
                    var deltaFrame = ResolveMoveDeltaFrame(deltaPx.x, frameWidth);
                    var deltaLane = !_config.allowVerticalDrag || laneHeight < 1e-3f
                        ? 0
                        : (int)math.round(deltaPx.y / laneHeight);

                    if (deltaFrame != 0 || deltaLane != 0)
                    {
                        var ids = new int[_selectedIds.Count];
                        _selectedIds.CopyTo(ids);
                        _itemsDragged.OnNext((ids, deltaFrame, deltaLane));
                    }

                    break;
                }
            }

            EndGesture();
            _view.MarkDirty(); // snaps the cosmetic live-preview translate back to the authoritative grid position
        }

        // A second finger turns whatever this gesture was into a pinch-zoom, and a pinch commits
        // nothing - not a move, not a trim, not a cut, not even a reselection. Called by the owning
        // view the moment the second pointer lands (BaseTimelineView.TrackPinchDown), which is
        // usually BEFORE the drag has crossed its threshold: that is exactly the state that used to
        // end as a click, because "did not move" is what a click is.

        /// <summary> Abandons the gesture in progress without committing anything. </summary>
        public void CancelGesture()
        {
            if (_dragPointerId == -1) return;

            if (_active.TryGetValue(_dragItemId, out var element))
            {
                if (element.Container.HasPointerCapture(_dragPointerId))
                    element.Container.ReleasePointer(_dragPointerId);
                ClearGesturePreview(element);
            }

            _dragPointerId = -1;
            _dragging = false;
            EndGesture();
            _view.MarkDirty(); // snaps every live preview translate back to the authoritative grid
        }

        private void EndGesture()
        {
            _dragEdge = TimelineItemEdge.None;
            _dragItemId = -1;
            _dragMode = TimelineToolMode.Selection;
            _carriedIds.Clear();

            // Every way a gesture ends comes through here - release, cancel, a pinch taking it
            // over - so the ticker is stopped in one place rather than at three.
            _view?.EndEdgeScroll();
        }

        // MarkDirty does NOT undo a width preview: Draw writes width/height only when the scale or
        // the data actually changed, so a resized element would keep the size the gesture left it
        // at forever. The content offset is ours alone and Draw never touches it at all.
        private void ClearGesturePreview(ItemElement element)
        {
            if (_dragEdge != TimelineItemEdge.None && _source.TryGetItem(_dragItemId, out var item))
                element.style.width = ResolveWidthPx(_dragItemId, item, _config.pixelsPerFrame * _view.Scale);

            if (element.Content != null) element.Content.style.translate = new Translate(0f, 0f);
        }

        #endregion

        private ItemElement CreateElement()
        {
            var element = new ItemElement(_config.template);
            _layer.Add(element); // in its OWN layer - z-order relative to lines/other layers is fixed

            element.Container.RegisterCallback<PointerDownEvent>(e => OnItemPointerDown(e, element));
            element.Container.RegisterCallback<PointerMoveEvent>(e => OnItemPointerMove(e, element));
            element.Container.RegisterCallback<PointerUpEvent>(e => OnItemPointerUp(e, element));
            // No per-item context callback of any kind: a secondary press is resolved by the VIEW,
            // which point-queries this drawer (TryGetItemAt) and opens the empty-space menu only when
            // the press missed every item. An item-side ContextClickEvent could not be made to win
            // reliably against the view's own PointerUp anyway - different event families, no defined
            // order between them.

            return element;
        }

        /// <summary>
        /// Clip. Visuals come entirely from the UXML template via CloneTree - the template content
        /// is cloned INSIDE this element (not into a separate TemplateContainer), so
        /// the ItemElement itself can be positioned/resized directly, and background/borders/corners
        /// are no longer hardcoded in code - the artist defines them in the template's USS.
        /// Text is found automatically as the first Label in the cloned tree.
        /// </summary>
        private sealed class ItemElement : VisualElement
        {
            /// <summary> Kept in sync every Draw (see TimelineItemsDrawer.Draw) since pooled elements are reused across different ids over time. </summary>
            public int CurrentId;

            /// <summary> The per-item class currently on Container (see TimelineItemsDrawer.ItemClass).
            /// Remembered rather than re-derived, since the element is pooled and the id it stood for
            /// last is gone by the time the class has to come off. </summary>
            public string AppliedClass;

            /// <summary> Whether the colour currently written into this element's inline style is
            /// the SELECTED one. What tells the tint pass that a selection change alone is a
            /// reason to run - see the pass itself in Draw. </summary>
            public bool TintedSelected;

            public readonly Label Text;

            /// <summary>
            /// The actual visual "skin" of the clip - found by name ("timeline-item-container")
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

            // NaN rather than 0 so a rented element always writes once: the pool hands back
            // whatever id it last stood for, offset included.

            /// <summary> Last offset applied to Text by TimelineItemsDrawer.ApplyLabelOffset. </summary>
            public float LabelOffsetPx = float.NaN;

            /// <summary> Is Text displayed right now (TimelineItemsDrawer.ApplyLabelVisibility). </summary>
            public bool LabelShown = true;

            /// <summary> Text holds nothing, or something another id left there, and must be
            /// rewritten on the next Draw that displays it. </summary>
            public bool TextStale = true;

            public ItemElement(VisualTreeAsset template)
            {
                // "timeline-item" carries the :hover USS rule - applied here regardless of
                // template, since CloneTree clones the template's CONTENT into this element,
                // not its own root class list.
                AddToClassList("timeline-item");

                // Position (not Ignore): needed for the native :hover pseudo-class to work at all,
                // and so click-to-target resolution sees this element. Pan/drag over an
                // UNselected clip still works as a pan (its own PointerDown callbacks - see
                // TimelineItemsDrawer.OnItemPointerDown - no-op and don't StopPropagation unless
                // the clip is already selected, in which case the gesture becomes a drag instead).
                pickingMode = PickingMode.Position;

                usageHints = UsageHints.DynamicTransform;
                style.position = new StyleEnum<Position>(Position.Absolute);

                if (template != null)
                {
                    template.CloneTree(this);
                    Text = this.Q<Label>("timeline-item-label");
                    Container = this.Q<VisualElement>("timeline-item-container");
                    Content = this.Q<VisualElement>("timeline-item-content");
                }

                // CLIPPING IS THE EXPENSIVE PART OF DRAWING A CLIP, and which of the two elements
                // carries it decides how expensive. UI Toolkit picks a clipping method per element:
                // an axis-aligned rect clips in the shader (batched with everything around it), a
                // ROUNDED one needs a stencil mask, which is a push and a pop around that element's
                // own content and therefore breaks the batch. This element used to have both
                // `overflow: hidden` AND `.timeline-item`'s border-radius, so every clip on screen
                // was its own mask - which is what a level whose objects are collapsed onto a
                // handful of layers and frames (an imported level's usual shape) pays thousands of
                // times over, in a paused editor with nothing moving.
                //
                // So the two jobs are split: this element CLIPS and is square, its inner container
                // ROUNDS and clips nothing. They have identical bounds, so nothing looks different -
                // `timeline-item-clipper` (TimelineStyle.uss) is what takes the radius and the
                // background off this one, leaving the container's own to show through.
                //
                // A point marker (TimelinePoint.uxml) has neither a label nor a content slot, so
                // NOTHING it holds can overflow and it takes no clip at all - it keeps the radius
                // and the plate its icon is drawn on.
                if (Text != null || Content != null)
                {
                    style.overflow = Overflow.Hidden;
                    AddToClassList("timeline-item-clipper");
                }

                // Covers both "no template at all" AND "template doesn't have a
                // timeline-item-container" - either way we need SOME element to own :checked.
                Container ??= CreateFallbackContainer();

                Text ??= CreateFallbackLabel();
            }

            // Triggered only if Template is not set or didn't have a timeline-item-container -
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
            /// UXML template for the clip. Expects a root VisualElement (background/corners/borders -
            /// up to the artist, defined in the template's USS) and one nested Label somewhere
            /// inside the tree - it is found automatically (first Label, Q&lt;Label&gt;()).
            /// null = minimal default visuals (see ItemElement.CreateFallbackVisuals).
            /// </summary>
            public VisualTreeAsset template;

            /// <summary> Width of one frame in pixels at Scale = 1. </summary>
            public float pixelsPerFrame;

            /// <summary> Height of one lane in pixels. Never scaled - the zoom is horizontal only. </summary>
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
                : this(template, pixelsPerFrame, laneHeight, overscanPx, warmupCount, true)
            {
            }

            public Config(VisualTreeAsset template,
                float pixelsPerFrame, float laneHeight, float overscanPx, int warmupCount, bool allowVerticalDrag)
                : this(template, pixelsPerFrame, laneHeight, overscanPx, warmupCount, allowVerticalDrag, true)
            {
            }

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