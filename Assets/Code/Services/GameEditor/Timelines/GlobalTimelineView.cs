using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.Shared;
using BH.Shared.Collections;
using Unity.Mathematics;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines
{
    public class GlobalTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource
    {
        private readonly KeybindingsService _keybindings;

        // ---- Test configuration; will later come from your services/settings ----
        private const int TestFrameCount = 5000;   // total frames on the timeline
        private const int TestLaneCount = 75;      // total lanes
        private const int TestItemCount = 2000;    // test clips
        private const float PixelsPerFrame = 20f;  // frame width at Scale = 1
        private const float LaneHeight = 24f;      // lane height at Scale = 1
        private const float RulerSpacingPx = 60f;  // shared MinSpacing for labels AND lines — grid matches text

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;

        // ---- Data (test). In production, dictionaries will be replaced by your services ----

        // Geometry: timelineId -> TimelineItem (the same as stored in the tree)
        private readonly Dictionary<int, TimelineItem> _items = new();

        // Binding: timelineId -> objectId of your domain.
        // TObject = int as placeholder; when connecting services it can be replaced
        // with your identifier type (Guid, EntityId, reference) — binder is generic.
        private readonly TimelineBindings<int> _bindings = new();

        // Version of the view's own geometry/data; bindings version lives in the binder.
        private int _dataVersion;

        /// <summary> Fired when a click resolves onto a specific timeline item. See TimelineItemsDrawer.ItemClicked. </summary>
        public event Action<int> ItemClicked;

        /// <summary> Fired whenever the playhead frame changes (handle drag or ruler scrub). See TimeArrowDrawer.CurrentFrameChanged. </summary>
        public event Action<int> CurrentFrameChanged;

        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;
        public void SetCurrentFrame(int frame) => _timeArrowDrawer.SetFrame(frame);

        public GlobalTimelineView(EditorSettings settings, KeybindingsService keybindings, VisualElement root)
            : base(keybindings, settings.TimelineInputConfig, root)
        {
            _keybindings = keybindings;

            var linesConfig = settings.FrameLinesDrawerConfig;
            linesConfig.pixelsPerFrame = PixelsPerFrame;
            linesConfig.minLineSpacingPx = RulerSpacingPx; // same spacing as labels => same grid
            _frameLinesDrawer = new FrameLinesDrawer(linesConfig);

            var itemsConfig = settings.TimelineItemsDrawerConfig;
            itemsConfig.pixelsPerFrame = PixelsPerFrame;
            itemsConfig.laneHeight = LaneHeight;
            _itemsDrawer = new TimelineItemsDrawer(itemsConfig, this);

            var frameTextConfig = settings.FrameTextDrawerConfig;
            frameTextConfig.pixelsPerFrame = PixelsPerFrame;
            frameTextConfig.minLabelSpacingPx = RulerSpacingPx;
            _frameTextDrawer = new FrameTextDrawer(frameTextConfig);

            var laneTextConfig = settings.LaneTextDrawerConfig;
            laneTextConfig.laneHeight = LaneHeight;
            _laneTextDrawer = new LaneTextDrawer(laneTextConfig, this);

            var arrowConfig = settings.TimeArrowDrawerConfig;
            arrowConfig.pixelsPerFrame = PixelsPerFrame;
            _timeArrowDrawer = new TimeArrowDrawer(arrowConfig, 42);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Content size in pixels is derived from the domain model (frames/lanes)
            SetSize(new float2(TestFrameCount * PixelsPerFrame, TestLaneCount * LaneHeight));

            // Registration order = z-order of layers within each container:
            //   main (_view):        FrameLines < Items < TimeArrow.line   (arrow line drawn ON TOP of clips)
            //   ruler (_viewHorizontal): FrameText < TimeArrow.handle      (arrow handle drawn ON TOP of frame labels)
            // TimeArrow satisfies both constraints by being registered last.
            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            SetTimeArrow(_timeArrowDrawer);

            // Binding change = change of displayed texts -> redraw.
            // ITimelineItemsSource.Version already accounts for binder version, so
            // the drawer on this Redraw will reread texts of living elements.
            _bindings.Changed += MarkDirty;

            // Forward the resolved item click outward — subscribe from wherever you need it.
            _itemsDrawer.ItemClicked += id => ItemClicked?.Invoke(id);
            _timeArrowDrawer.CurrentFrameChanged += frame => CurrentFrameChanged?.Invoke(frame);

            FillTestData();
        }

        // ==================== ITimelineItemsSource ====================

        // Any change in geometry OR bindings changes the final source version
        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);

        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);

        string ITimelineItemsSource.GetItemText(int id)
        {
            // timelineId -> objectId -> object text.
            // If there is no binding — show the timelineId itself (diagnostically useful).
            return _bindings.TryGet(id, out var objectId)
                ? GetObjectText(objectId)
                : id.ToString();
        }

        /// <summary>
        /// STUB for getting real object text by objectId.
        /// This will become a query to your service (asset name, clip name, etc.).
        /// When object texts change on the service side — increment _dataVersion
        /// (or trigger binder) and call MarkDirty, living elements will reread texts.
        /// </summary>
        private string GetObjectText(int objectId) => $"Object {objectId}";

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;

        // STUB for lane names — test data; will be replaced by track service
        string ITimelineLaneSource.GetLaneText(int lane) => $"Track {lane}";

        // ==================== Data mutations (contract sample) ====================

        /// <summary>
        /// Example of a correct element mutation: tree (Remove+Add), data dictionary,
        /// version, redraw. Version-contract guarantees that the drawer will update
        /// both position, width and text of an already visible element.
        /// </summary>
        public void UpdateTestItem(in TimelineItem item)
        {
            RemoveTimelineItem(item.Id);
            AddTimelineItem(item); // MarkDirty inside
            _items[item.Id] = item;
            unchecked { _dataVersion++; }
        }

        private void FillTestData()
        {
            var random = new System.Random(42); // fixed seed — reproducible picture

            for (var id = 0; id < TestItemCount; id++)
            {
                var lane = random.Next(0, TestLaneCount);
                var startFrame = random.Next(0, TestFrameCount - 60);
                var durationFrames = random.Next(4, 60);

                // Units — FRAMES and LANES (not pixels!), see convention in BaseTimelineView.TimelineTree API
                var item = new TimelineItem(id, startFrame, durationFrames, lane);

                _items.Add(id, item);
                AddTimelineItem(item);

                // Binding stub: objectId = timelineId. When connecting services
                // real identifiers of your objects will go here.
                _bindings.Bind(id, id);
            }

            unchecked { _dataVersion++; }
        }
    }
}