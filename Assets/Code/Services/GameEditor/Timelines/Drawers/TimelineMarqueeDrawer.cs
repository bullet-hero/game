using System;
using BH.Services.GameEditor.Timelines.Utils;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    // THE ONE DRAWER THAT DRAWS NOTHING MOST OF THE TIME. Every other one here renders whatever the
    // viewport query returned; this one renders a GESTURE, so it is empty until a drag starts and
    // empty again the moment it ends - which is also why it is the only one with a ticker.
    //
    // The box is held in FRAMES AND LANES, never in pixels, and Draw recomputes its rectangle from
    // the context's own Scale. That is what makes a zoom mid-drag (shift+wheel with the button
    // still down) leave the box on the same cells instead of on the same pixels, and it costs
    // nothing: the conversion is the same one TimelineMarqueeMath already owns.

    /// <summary>
    /// The Marquee tool's box: a marching dashed rectangle over the frame/lane grid, shown while a
    /// drag is in flight. Registered LAST so it draws over the clips and the playhead - see
    /// BaseTimelineView.CreateContentLayer on why registration order is z-order.
    /// </summary>
    public sealed class TimelineMarqueeDrawer : ITimelineDrawer
    {
        // 30 Hz rather than every frame: the crawl is a hint that a gesture is live, and the
        // difference between 30 and 60 is not visible on a 6px pattern - while a schedule running
        // on a hidden panel is a cost this editor pays in several places already.
        private const long MarchIntervalMs = 33;

        private readonly Config _config;

        private BaseTimelineView _view;
        private VisualElement _layer;
        private TimelineMarqueeMesh _mesh;
        private IVisualElementScheduledItem _march;

        private TimelineMarqueeMath.MarqueeRect _rect;
        private bool _active;
        private float _phasePx;

        public TimelineMarqueeDrawer(in Config config) => _config = config;

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _layer = view.CreateContentLayer("timeline-marquee-layer");
            _layer.pickingMode = PickingMode.Ignore;

            _mesh = new TimelineMarqueeMesh();
            _mesh.SetStyle(_config.thicknessPx, _config.dashStepPx, _config.colorA, _config.colorB,
                _config.fillColor);
            _layer.Add(_mesh);
        }

        public void Draw(in TimelineDrawContext context)
        {
            if (!_active) return;

            // Re-resolved rather than cached: a scroll leaves the layer where it is (the container
            // moves), but a ZOOM changes what a frame measures, and the box has to follow the cells.
            _mesh.SetBox(TimelineMarqueeMath.ToContentRect(_rect,
                _config.pixelsPerFrame * context.Scale, _config.laneHeight,
                _view.ContentOffsetFrames, _view.MinLane));
        }

        /// <summary> Shows (or moves) the box. Idempotent - called on every pointer move. </summary>
        public void Show(in TimelineMarqueeMath.MarqueeRect rect)
        {
            _rect = rect;
            _active = true;

            _mesh.SetBox(TimelineMarqueeMath.ToContentRect(rect,
                _config.pixelsPerFrame * _view.Scale, _config.laneHeight,
                _view.ContentOffsetFrames, _view.MinLane));

            // Resumed rather than recreated: schedule() allocates, and a gesture is started and
            // ended dozens of times a minute.
            if (_march == null) _march = _view.Root.schedule.Execute(Advance).Every(MarchIntervalMs);
            else _march.Resume();
        }

        /// <summary> Hides the box and stops the crawl - the end of a gesture, and its cancellation. </summary>
        public void Hide()
        {
            _active = false;
            _march?.Pause();
            _mesh.Hide();
        }

        public void Dispose()
        {
            _march?.Pause();
            _march = null;
        }

        // A fixed increment per tick rather than a read of the wall clock: a hitch then costs the
        // crawl a frame of travel instead of a jump, which is what the dash pattern would show.
        private void Advance()
        {
            _phasePx += _config.speedPxPerSecond * (MarchIntervalMs / 1000f);

            // The MESH repaints, never the view: BaseTimelineView.MarkDirty queries the segment tree
            // and walks every drawer's pool, flipping display on elements as it goes, and doing that
            // thirty times a second on a level with thousands of clips is a stutter with no visible
            // cause. Nothing else on the timeline moves while the box crawls.
            _mesh.SetPhase(_phasePx);
        }

        // pixelsPerFrame/laneHeight are NOT this group's own numbers - the view passes the ones its
        // items drawer already uses (Audio's 64, Local's and Events' 26, everyone else's shared
        // config), since a box drawn on a different grid from the clips it catches is worse than no
        // box. Everything else here is cosmetic and shared.

        /// <summary> Grid step of the timeline this box is drawn on, plus the pattern's own look. </summary>
        [Serializable]
        public struct Config
        {
            public float pixelsPerFrame;
            public float laneHeight;

            /// <summary> Line weight of the border, in pixels. </summary>
            public float thicknessPx;

            /// <summary> Length of one dash, in pixels. Two of them make one colour cycle. </summary>
            public float dashStepPx;

            /// <summary> How fast the pattern crawls, in pixels per second. </summary>
            public float speedPxPerSecond;

            // DELIBERATELY NOT DERIVED FROM EditorSettings.World's MarchingLineColorA/B. That pair is
            // opaque black and white, which is right for a border around one object in the level and
            // wrong for an overlay that can cover half a timeline; deriving these would also mean a
            // tweak to the world border silently repainting this box.

            /// <summary> First dash colour. </summary>
            public Color colorA;

            /// <summary> Second dash colour - the dashes alternate between the two. </summary>
            public Color colorB;

            /// <summary> Wash over the boxed area. <see cref="Color.clear"/> draws none. </summary>
            public Color fillColor;

            public Config(float pixelsPerFrame, float laneHeight, float thicknessPx, float dashStepPx,
                float speedPxPerSecond, Color colorA, Color colorB, Color fillColor)
            {
                this.pixelsPerFrame = pixelsPerFrame;
                this.laneHeight = laneHeight;
                this.thicknessPx = thicknessPx;
                this.dashStepPx = dashStepPx;
                this.speedPxPerSecond = speedPxPerSecond;
                this.colorA = colorA;
                this.colorB = colorB;
                this.fillColor = fillColor;
            }

            /// <summary> The look only - a view fills the two grid numbers in from its own config. </summary>
            public static Config Default => new(
                pixelsPerFrame: 10f,
                laneHeight: 24f,
                thicknessPx: 1.5f,
                dashStepPx: 6f,
                speedPxPerSecond: 24f,
                colorA: new Color(0.55f, 0.76f, 1f, 0.8f),
                colorB: new Color(0.12f, 0.18f, 0.28f, 0.55f),
                fillColor: new Color(0.55f, 0.76f, 1f, 0.08f));

            /// <summary> The same look on another timeline's grid. </summary>
            public Config WithGrid(float pixelsPerFrameValue, float laneHeightValue)
                => new(pixelsPerFrameValue, laneHeightValue, thicknessPx, dashStepPx,
                    speedPxPerSecond, colorA, colorB, fillColor);
        }
    }
}
