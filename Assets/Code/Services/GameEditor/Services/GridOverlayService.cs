using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Draws the editor's viewport grid: one inframe line object per visible grid line, rebuilt from
    /// the camera's own rect every tick. A BaseInframeService like the selection border and the
    /// gizmo handles, so it keeps drawing while playback is paused - and, like them, it is made of
    /// ordinary render objects rather than of anything Unity Editor gizmos could provide.
    ///
    /// Five things about it are decisions rather than details:
    ///
    /// The grid is INFINITE and only its intersection with the viewport exists as objects
    /// (Utils/GridMath). Line count therefore tracks the SCREEN, not the level: panning across ten
    /// thousand cells allocates nothing after the first frame, because every line's world position
    /// is recomputed from its index each tick and the object list only grows when the visible count
    /// does. Past EditorSettings.World.GridMaxLinesPerAxis a level of the grid switches itself off
    /// instead of being thinned - see GridMath's own header.
    ///
    /// The CELL follows the zoom by whole decades, and two of them are drawn at once - the coarse
    /// level whole, the fine one at however far it has faded in (GridMath.ResolveLevels). So there
    /// are four runs of objects here rather than two, and the two levels resolve INDEPENDENTLY
    /// against the line cap: a viewport holding no coarse line at all is an ordinary state at a
    /// large authored cell size, and dropping a perfectly readable fine level with it would be a
    /// bug. Only both failing draws nothing.
    ///
    /// A fine line whose index is a multiple of ten sits exactly where a coarse one does, and is
    /// SKIPPED - two lines in one place blend the colour twice, and that tenth line then reads as
    /// brighter than the rest. The skip is conditional on the coarse level actually being drawn, or
    /// the same reasoning would punch a hole every ten cells.
    ///
    /// The HUE is never authored: it is the inverse of the camera background the level is showing on
    /// the current frame (LevelFrameState.FrameBackground, the same value EditorCameraService paints
    /// the camera with), so a grid drawn over a level that animates its background follows it rather
    /// than disappearing into it. Only the opacity is the author's (GameEditorSettings.Grid.Opacity),
    /// and the background's own alpha never takes part - see ResolveColor.
    ///
    /// Lines sit on ONE shared layer (ValueRules.MinLayerGrid), unlike every other overlay here,
    /// which spends a LayerPolicy slot per piece. Those need distinct layers because their pieces
    /// overlap in different colours and the draw order between them is visible; a grid's lines are
    /// one colour, so the only place ordering could show is a crossing, where both answers look
    /// identical.
    /// </summary>
    public class GridOverlayService : BaseInframeService
    {
        private readonly EditorPreviewModeService _preview;
        private readonly GridModeService _gridMode;
        private readonly EditorSettings _settings;
        private readonly CameraDragViewportSettings _cameraSettings;
        private readonly InframeObjectIdPool _idPool;
        private readonly LevelStateBuilder _builder;
        private readonly Camera _camera;

        // Lines of constant X and of constant Y, kept as separate runs rather than one: the two axes
        // resolve their own counts, and a shared list would have to renumber the second half every
        // time the first one changed length. The two decades are kept apart for the same reason -
        // each resolves its own count, and either one of them can be the only one drawn.
        private readonly List<ObjectId> _coarseVertical = new(64);
        private readonly List<ObjectId> _coarseHorizontal = new(64);
        private readonly List<ObjectId> _fineVertical = new(64);
        private readonly List<ObjectId> _fineHorizontal = new(64);

        public GridOverlayService(GridModeService gridMode, EditorSettings settings,
            CameraDragViewportSettings cameraSettings, InframeObjectIdPool idPool,
            LevelStateBuilder builder, Camera camera, GameData gameData, LevelPlayer player,
            EditorPreviewModeService preview)
            : base(gameData, player)
        {
            _preview = preview;
            _gridMode = gridMode;
            _settings = settings;
            _cameraSettings = cameraSettings;
            _idPool = idPool;
            _builder = builder;
            _camera = camera;
        }

        // Every editor overlay answers the preview key the same way - see
        // EditorPreviewModeService for why it is a teardown rather than a draw flag.
        protected override bool Hidden => _preview.OverlaysHidden;

        // Nothing is created up front: with the grid switched off it owns no objects at all, and
        // with it on the first Update builds exactly the lines the viewport contains.
        protected override void Create(ref LevelState levelState) { }

        protected override void Destroy(ref LevelState levelState) => ReleaseAll(ref levelState);

        private void ReleaseAll(ref LevelState levelState)
        {
            ReleaseCoarse(ref levelState);
            ReleaseFine(ref levelState);
        }

        private void ReleaseCoarse(ref LevelState levelState)
        {
            Release(_coarseVertical, 0, ref levelState);
            Release(_coarseHorizontal, 0, ref levelState);
        }

        private void ReleaseFine(ref LevelState levelState)
        {
            Release(_fineVertical, 0, ref levelState);
            Release(_fineHorizontal, 0, ref levelState);
        }

        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            // levelInitialized says the level is loaded, not that the native buffers are still
            // alive - Play-mode exit destroys scopes in an order Unity does not define. Same guard
            // shape as EditorCameraService's.
            if (!levelState.Initialized) return;

            if (!_gridMode.Enabled)
            {
                ReleaseAll(ref levelState);
                return;
            }

            var levels = GridMath.ResolveLevels(GameData.Settings.GameEditor.Grid.Size,
                _camera.orthographicSize, _cameraSettings.DefaultSize);
            if (!levels.Drawable)
            {
                ReleaseAll(ref levelState);
                return;
            }

            var center = ((float3)(Vector3)_camera.transform.position).xy;
            var halfSize = new float2(_camera.orthographicSize * _camera.aspect, _camera.orthographicSize);
            var maxLines = _settings.World.GridMaxLinesPerAxis;

            var drawCoarse = GridMath.TryResolve(center, halfSize, levels.CoarseCell, maxLines,
                out var coarseFirst, out var coarseCount);
            // Declared up front rather than through `out var` inside the condition: definite
            // assignment does not travel through a bool variable, so the compiler cannot see that
            // the two are only ever read under drawFine.
            var fineFirst = int2.zero;
            var fineCount = int2.zero;
            var drawFine = levels.FineDrawn && GridMath.TryResolve(center, halfSize, levels.FineCell,
                maxLines, out fineFirst, out fineCount);

            if (!drawCoarse && !drawFine)
            {
                ReleaseAll(ref levelState);
                return;
            }

            var color = ResolveColor(ref levelFrameState);
            var thickness = _settings.World.GridLineThickness * ComputeSizeMultiplier();

            // A line spans the whole visible extent of the OTHER axis, grown by one COARSE cell so
            // its ends are always off screen - a line that stopped exactly at the viewport edge
            // would show its own cap the moment a rounding went the other way.
            var min = center - halfSize - levels.CoarseCell;
            var max = center + halfSize + levels.CoarseCell;

            if (drawCoarse)
            {
                DrawRun(_coarseVertical, true, coarseFirst.x, coarseCount.x, false, levels.CoarseCell,
                    min, max, thickness, color, ref levelState);
                DrawRun(_coarseHorizontal, false, coarseFirst.y, coarseCount.y, false, levels.CoarseCell,
                    min, max, thickness, color, ref levelState);
            }
            else
            {
                ReleaseCoarse(ref levelState);
            }

            if (!drawFine)
            {
                ReleaseFine(ref levelState);
                return;
            }

            var fineColor = new float4(color.xyz, color.w * levels.FineOpacity);

            DrawRun(_fineVertical, true, fineFirst.x, fineCount.x, drawCoarse, levels.FineCell,
                min, max, thickness, fineColor, ref levelState);
            DrawRun(_fineHorizontal, false, fineFirst.y, fineCount.y, drawCoarse, levels.FineCell,
                min, max, thickness, fineColor, ref levelState);
        }

        // One loop for all four runs: which axis a run belongs to only decides which coordinate its
        // lines vary along, and dropping the ones a coarser level already draws is a skip inside it.
        // Two near-identical loops would have to be kept in step by hand for no gain.

        /// <summary> Writes one axis' run of one level, skipping the lines the coarse level already
        /// draws when <paramref name="skipCoarse"/> says it is drawing them. </summary>
        private void DrawRun(List<ObjectId> lines, bool vertical, int firstIndex, int count,
            bool skipCoarse, float cell, float2 min, float2 max, float thickness, float4 color,
            ref LevelState levelState)
        {
            Resize(lines, skipCoarse ? GridMath.MinorLineCount(firstIndex, count) : count, ref levelState);

            var cursor = 0;
            for (var i = 0; i < count; i++)
            {
                if (skipCoarse && GridMath.IsCoarseLine(firstIndex + i)) continue;

                var position = GridMath.LinePosition(firstIndex, i, cell);
                var pointA = vertical ? new float2(position, min.y) : new float2(min.x, position);
                var pointB = vertical ? new float2(position, max.y) : new float2(max.x, position);
                SetLine(lines[cursor++], pointA, pointB, thickness, color, ref levelState);
            }
        }

        // The background's OWN alpha is deliberately dropped rather than multiplied in: a level
        // that fades its background out would otherwise fade the grid out with it, and a guide that
        // vanishes while the content it guides is still on screen is worse than no guide. Only the
        // three colour channels are read; the alpha is the author's own setting, whole.

        /// <summary> The inverse of what the camera is painting this frame, at the author's own
        /// opacity. A background animated by the level takes the grid's hue with it. </summary>
        private float4 ResolveColor(ref LevelFrameState levelFrameState)
        {
            var background = levelFrameState.Initialized
                ? levelFrameState.FrameBackground.Value
                : new float4(0f, 0f, 0f, 1f);

            var opacity = math.saturate(GameData.Settings.GameEditor.Grid.Opacity);
            return new float4(1f - background.x, 1f - background.y, 1f - background.z, opacity);
        }

        /// <summary> Keeps the on-screen thickness roughly constant across zoom, the same way every
        /// gizmo handle does - without it a grid line is hairline zoomed out and a bar zoomed in. </summary>
        private float ComputeSizeMultiplier()
            => _camera.orthographicSize / _cameraSettings.DefaultSize;

        // Both writes are cheap main-thread ones (a transform struct and a colour keyframe slot),
        // which is what lets every visible line be rewritten every tick instead of being diffed:
        // panning moves every line by a sub-cell amount anyway, so a diff would find them all dirty.
        private void SetLine(ObjectId objectId, float2 pointA, float2 pointB, float thickness,
            float4 color, ref LevelState levelState)
        {
            levelState.Instances.SetInframe(objectId,
                LineChildrenData.BuildTransform(pointA, pointB, thickness, ValueRules.MinLayerGrid));
            levelState.ShapeInstances.ColorStates.SetElement(objectId, 0, Color4X4KeyState.GetDefault(color));
        }

        private void Resize(List<ObjectId> lines, int count, ref LevelState levelState)
        {
            if (lines.Count > count)
            {
                Release(lines, count, ref levelState);
                return;
            }

            // The colour and transform of a fresh line are overwritten by this same tick's SetLine -
            // creating it at zero size keeps the creation path from needing the values at all.
            while (lines.Count < count)
            {
                var objectId = _idPool.Get();
                _builder.AddInframeShape(objectId, ObjectId.Null, true, ShapeId.Square.Fill, ShapeId.Null,
                    LineChildrenData.BuildTransform(float2.zero, float2.zero, 0f, ValueRules.MinLayerGrid),
                    float4.zero, ref levelState);
                lines.Add(objectId);
            }
        }

        private void Release(List<ObjectId> lines, int keep, ref LevelState levelState)
        {
            for (var i = lines.Count - 1; i >= keep; i--)
            {
                _builder.RemoveInframeShape(lines[i], ref levelState);
                _idPool.Return(lines[i]);
                lines.RemoveAt(i);
            }
        }
    }
}
