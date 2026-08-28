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
    /// Three things about it are decisions rather than details:
    ///
    /// The grid is INFINITE and only its intersection with the viewport exists as objects
    /// (Utils/GridMath). Line count therefore tracks the SCREEN, not the level: panning across ten
    /// thousand cells allocates nothing after the first frame, because every line's world position
    /// is recomputed from its index each tick and the object list only grows when the visible count
    /// does. Past EditorSettings.World.GridMaxLinesPerAxis the grid switches itself off entirely instead of
    /// being thinned - see GridMath's own header.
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
        private readonly GridModeService _gridMode;
        private readonly EditorSettings _settings;
        private readonly CameraDragViewportSettings _cameraSettings;
        private readonly InframeObjectIdPool _idPool;
        private readonly LevelStateBuilder _builder;
        private readonly Camera _camera;

        // Lines of constant X and of constant Y, kept as two runs rather than one: the two axes
        // resolve their own counts, and a shared list would have to renumber the second half every
        // time the first one changed length.
        private readonly List<ObjectId> _vertical = new(64);
        private readonly List<ObjectId> _horizontal = new(64);

        public GridOverlayService(GridModeService gridMode, EditorSettings settings,
            CameraDragViewportSettings cameraSettings, InframeObjectIdPool idPool,
            LevelStateBuilder builder, Camera camera, GameData gameData, LevelPlayer player)
            : base(gameData, player)
        {
            _gridMode = gridMode;
            _settings = settings;
            _cameraSettings = cameraSettings;
            _idPool = idPool;
            _builder = builder;
            _camera = camera;
        }

        // Nothing is created up front: with the grid off (the default) it owns no objects at all,
        // and with it on the first Update builds exactly the lines the viewport contains.
        protected override void Create(ref LevelState levelState) { }

        protected override void Destroy(ref LevelState levelState)
        {
            Release(_vertical, 0, ref levelState);
            Release(_horizontal, 0, ref levelState);
        }

        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            // levelInitialized says the level is loaded, not that the native buffers are still
            // alive - Play-mode exit destroys scopes in an order Unity does not define. Same guard
            // shape as EditorCameraService's.
            if (!levelState.Initialized) return;

            if (!_gridMode.Enabled)
            {
                Release(_vertical, 0, ref levelState);
                Release(_horizontal, 0, ref levelState);
                return;
            }

            var cell = GameData.Settings.GameEditor.Grid.Size;
            var center = ((float3)(Vector3)_camera.transform.position).xy;
            var halfSize = new float2(_camera.orthographicSize * _camera.aspect, _camera.orthographicSize);

            if (!GridMath.TryResolve(center, halfSize, cell, _settings.World.GridMaxLinesPerAxis,
                    out var firstIndex, out var count))
            {
                Release(_vertical, 0, ref levelState);
                Release(_horizontal, 0, ref levelState);
                return;
            }

            var color = ResolveColor(ref levelFrameState);
            var thickness = _settings.World.GridLineThickness * ComputeSizeMultiplier();

            // A line spans the whole visible extent of the OTHER axis, grown by one cell so its ends
            // are always off screen - a line that stopped exactly at the viewport edge would show
            // its own cap the moment a rounding went the other way.
            var min = center - halfSize - cell;
            var max = center + halfSize + cell;

            Resize(_vertical, count.x, ref levelState);
            for (var i = 0; i < count.x; i++)
            {
                var x = GridMath.LinePosition(firstIndex.x, i, cell);
                SetLine(_vertical[i], new float2(x, min.y), new float2(x, max.y), thickness, color, ref levelState);
            }

            Resize(_horizontal, count.y, ref levelState);
            for (var i = 0; i < count.y; i++)
            {
                var y = GridMath.LinePosition(firstIndex.y, i, cell);
                SetLine(_horizontal[i], new float2(min.x, y), new float2(max.x, y), thickness, color, ref levelState);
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
