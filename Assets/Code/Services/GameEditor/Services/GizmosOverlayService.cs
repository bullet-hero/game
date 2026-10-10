using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.SDK.Transforms;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Services
{
    /// <summary> One created inframe render object belonging to a gizmo handle set, and which part
    /// of the gizmo it represents (for GizmosInputService's hit-testing/drag). Layer is its own
    /// individually-allocated LayerPolicy.DefaultGizmos slot - every piece (shaft, head, center,
    /// ring, ...) gets a DISTINCT layer, not one shared per handle set, so overlapping pieces of
    /// the SAME gizmo (e.g. a shaft and its own head meeting at the tip, or the center square
    /// sitting near both axis handles) never clip/z-fight against each other. </summary>
    public readonly struct GizmoHandleInstance
    {
        public readonly ObjectId InframeId;
        public readonly GizmoHandlePart Part;
        public readonly AnchorPoint AnchorPoint;
        public readonly float Layer;

        public GizmoHandleInstance(ObjectId inframeId, GizmoHandlePart part, AnchorPoint anchorPoint, float layer)
        {
            InframeId = inframeId;
            Part = part;
            AnchorPoint = anchorPoint;
            Layer = layer;
        }
    }

    /// <summary>
    /// Draws the active-mode gizmo handles for every selected+in-frame object, mirroring
    /// InframeSelectionService's per-object Reconcile shape but generalized to N handle pieces per
    /// mode instead of always-4. Runs regardless of pause (BaseInframeService), same as the
    /// selection border - only the ABILITY TO DRAG is gated on pause, by GizmosInputService.
    ///
    /// Handles are parented to the selected object itself (LevelStateBuilder.AddInframeShape's
    /// parentId), exactly like MarchingLinesPool's dashes - the engine composes their world
    /// transforms, and GizmosInputService hit-tests each handle's own GlobalTransforms entry. The
    /// object's scale is cancelled per piece (GizmosShapeFactory's `unscale`), never inherited.
    ///
    /// No separate "live drag override" mechanism is needed: GizmosInputService writes a drag's
    /// live value directly into the same native keyframe slot the final operation will commit (see
    /// that class), so the next Tick's ordinary Simulate already reflects it in GlobalTransforms -
    /// this class just always reads GlobalTransforms as normal.
    /// </summary>
    public class GizmosOverlayService : BaseInframeService
    {
        /// <summary> Snap step config, modeled on BaseTimelineView.Config - the only new numeric
        /// config this feature adds to EditorSettings (handle *shape* geometry lives in
        /// GizmosShapeFactory's own local consts instead, for independent per-mode tuning). </summary>
        [Serializable]
        public struct Config
        {
            public float positionStep;
            public float rotationDegreesStep;
            public float rotationRadiansStep;
            public float scaleStep;
            public float anchorPivotStep;

            public static Config Default => new()
            {
                positionStep = 0.25f,
                rotationDegreesStep = 15f,
                rotationRadiansStep = math.radians(15f),
                scaleStep = 0.1f,
                anchorPivotStep = 0.5f,
            };
        }

        private const int LayerPoolCapacity = 256;

        private readonly EditorPreviewModeService _preview;
        private readonly SelectionService _selection;
        private readonly GizmosModeService _gizmosMode;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _idPool;
        private readonly EditorSettings _settings;
        private readonly CameraDragViewportSettings _cameraSettings;
        private readonly Camera _camera;

        private NativePool<float, LayerPolicy> _layers;

        private readonly Dictionary<ObjectId, List<GizmoHandleInstance>> _handles = new();
        private readonly HashSet<ObjectId> _framePresentIds = new();
        private readonly List<ObjectId> _toRemoveBuffer = new();

        private GizmosMode _builtMode = GizmosMode.None;

        /// <summary> Read-only view for GizmosInputService's hit-testing - keyed by the SELECTED
        /// object's own id, not the handle inframe ids themselves. </summary>
        public IReadOnlyDictionary<ObjectId, List<GizmoHandleInstance>> ActiveHandles => _handles;

        public GizmosOverlayService(SelectionService selection, GizmosModeService gizmosMode,
            LevelStateBuilder builder, InframeObjectIdPool idPool, EditorSettings settings,
            CameraDragViewportSettings cameraSettings, Camera camera, GameData gameData,
            LevelPlayer player, EditorPreviewModeService preview)
            : base(gameData, player)
        {
            _preview = preview;
            _selection = selection;
            _gizmosMode = gizmosMode;
            _builder = builder;
            _idPool = idPool;
            _settings = settings;
            _cameraSettings = cameraSettings;
            _camera = camera;

            _layers = new NativePool<float, LayerPolicy>(LayerPolicy.DefaultGizmos, LayerPoolCapacity,
                Allocator.Persistent);
        }

        public override void Dispose()
        {
            base.Dispose();
            _layers.Dispose();
        }

        // Every editor overlay answers the preview key the same way - see
        // EditorPreviewModeService for why it is a teardown rather than a draw flag.
        protected override bool Hidden => _preview.OverlaysHidden;

        protected override void Create(ref LevelState levelState)
        {
        }

        protected override void Destroy(ref LevelState levelState)
        {
            foreach (var pair in _handles)
                DestroyHandles(pair.Value, ref levelState);
            _handles.Clear();
        }

        // The handles were authored against a desktop viewport and read as oversized in every one
        // since - a phone's viewport is a fraction of the screen, and a handle wide enough to cover
        // the object it is dragging is worse than one that is slightly hard to grab. Halving here
        // rather than in GizmosShapeFactory's per-mode constants keeps every mode in proportion with
        // every other, and rather than in Gizmos.Scale's default because that number is the AUTHOR's
        // (a settings file already written keeps its 1 and would not have moved).
        private const float BaseScale = 0.5f;

        private float ComputeSizeMultiplier()
            => (_camera.orthographicSize / _cameraSettings.DefaultSize)
               * GameData.Settings.GameEditor.Gizmos.Scale * BaseScale;

        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var mode = _gizmosMode.ActiveMode;

            if (mode != _builtMode)
            {
                foreach (var pair in _handles)
                    DestroyHandles(pair.Value, ref levelState);
                _handles.Clear();

                _builtMode = mode;
            }

            if (!mode.HasHandles()) return;

            _framePresentIds.Clear();
            var frameIds = levelFrameState.FrameIds;
            for (var i = 0; i < frameIds.InstanceCount; i++)
                _framePresentIds.Add(frameIds.Ids[i]);

            // Read as empty inside Prefab Mode: SelectedIds then holds the open TEMPLATE's ids, which
            // are unique only within that scope and can numerically equal a level object's, so a
            // handle built off one would grab the wrong object. Reading it as empty rather than
            // returning early lets the teardown below clear what the transition left behind.
            var selectionApplies = GameData.ActivePrefabId == null;

            _toRemoveBuffer.Clear();
            foreach (var objectId in _handles.Keys)
            {
                if (!selectionApplies || !_selection.IsSelected(objectId)
                                      || !_framePresentIds.Contains(objectId))
                    _toRemoveBuffer.Add(objectId);
            }

            foreach (var objectId in _toRemoveBuffer)
            {
                DestroyHandles(_handles[objectId], ref levelState);
                _handles.Remove(objectId);
            }

            if (!selectionApplies) return;

            var sizeMultiplier = ComputeSizeMultiplier();

            using var enumerator = _selection.SelectedIds.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var objectId = enumerator.Current;
                if (!_framePresentIds.Contains(objectId)) continue;

                var frameIndex = levelFrameState.FrameIds.Id2Index[objectId];
                var transform = levelFrameState.FrameInstances.GlobalTransforms[frameIndex];
                var parent = ResolveParentTransform(objectId, ref levelFrameState, out var hasParent);

                // A root object's anchors change nothing (the parenting job never applies them), so
                // it gets no anchor handles rather than ones that move while the object stands still.
                if (mode == GizmosMode.Anchors && !hasParent)
                {
                    if (_handles.Remove(objectId, out var stale)) DestroyHandles(stale, ref levelState);
                    continue;
                }

                if (!_handles.TryGetValue(objectId, out var handles))
                {
                    handles = BuildHandles(mode, objectId, transform, parent, sizeMultiplier, ref levelState);
                    _handles.Add(objectId, handles);
                }
                else
                {
                    UpdateHandles(mode, handles, transform, parent, sizeMultiplier, ref levelState);
                }
            }
        }

        private static float2 OriginOffset(RectTransform2D transform)
            => transform.size * (transform.pivot - 0.5f);

        /// <summary> The composed transform of <paramref name="objectId"/>'s parent this frame, or
        /// <see cref="RectTransform2D.Default"/> with <paramref name="hasParent"/> false for a root
        /// (or a parent absent from the frame). Shared with GizmosInputService's drag math. </summary>
        internal static RectTransform2D ResolveParentTransform(ObjectId objectId, ref LevelFrameState levelFrameState,
            out bool hasParent)
        {
            hasParent = false;
            var frameIds = levelFrameState.FrameIds;
            if (!frameIds.Id2Index.TryGetValue(objectId, out var index)) return RectTransform2D.Default;

            var parentFrameIndex = frameIds.ParentFrameIndexes[index];
            if (parentFrameIndex < 0) return RectTransform2D.Default;

            hasParent = true;
            return levelFrameState.FrameInstances.GlobalTransforms[parentFrameIndex];
        }

        private List<GizmoHandleInstance> BuildHandles(GizmosMode mode, ObjectId parentId,
            RectTransform2D transform, RectTransform2D parent, float sizeMultiplier, ref LevelState levelState)
        {
            var unscale = GizmosMath.InverseScale(transform.scale);
            switch (mode)
            {
                case GizmosMode.Position:
                case GizmosMode.Pivot:
                    return BuildPointHandle(parentId, OriginOffset(transform), unscale, AnchorPoint.None,
                        sizeMultiplier, 0f, ref levelState);
                case GizmosMode.Rotation:
                    return BuildRingHandle(parentId, OriginOffset(transform), unscale, sizeMultiplier, ref levelState);
                case GizmosMode.Scale:
                case GizmosMode.Size:
                    return BuildScaleHandle(parentId, OriginOffset(transform), unscale, sizeMultiplier,
                        ref levelState);
                case GizmosMode.Anchors:
                    return BuildAnchorsHandles(parentId, transform, parent, unscale, sizeMultiplier, ref levelState);
                default:
                    return new List<GizmoHandleInstance>();
            }
        }

        private void UpdateHandles(GizmosMode mode, List<GizmoHandleInstance> handles,
            RectTransform2D transform, RectTransform2D parent, float sizeMultiplier, ref LevelState levelState)
        {
            var unscale = GizmosMath.InverseScale(transform.scale);
            switch (mode)
            {
                case GizmosMode.Position:
                case GizmosMode.Pivot:
                    UpdatePointHandle(handles, OriginOffset(transform), unscale, sizeMultiplier, 0f, ref levelState);
                    break;
                case GizmosMode.Rotation:
                    UpdateRingHandle(handles, OriginOffset(transform), unscale, sizeMultiplier, ref levelState);
                    break;
                case GizmosMode.Scale:
                case GizmosMode.Size:
                    UpdateScaleHandle(handles, OriginOffset(transform), unscale, sizeMultiplier, ref levelState);
                    break;
                case GizmosMode.Anchors:
                    UpdateAnchorsHandles(handles, transform, parent, unscale, sizeMultiplier, ref levelState);
                    break;
            }
        }

        // ==================== Position / Pivot / Anchors (shared shape) ====================

        private float4 AxisColor(bool isXAxis, AnchorPoint anchorPoint)
        {
            if (anchorPoint == AnchorPoint.Min) return _settings.Gizmos.AnchorMinColor.ToFloat4();
            if (anchorPoint == AnchorPoint.Max) return _settings.Gizmos.AnchorMaxColor.ToFloat4();
            return (isXAxis ? _settings.Gizmos.AxisXColor : _settings.Gizmos.AxisYColor).ToFloat4();
        }

        private float4 CenterColor(AnchorPoint anchorPoint)
        {
            if (anchorPoint == AnchorPoint.Min) return _settings.Gizmos.AnchorMinColor.ToFloat4();
            if (anchorPoint == AnchorPoint.Max) return _settings.Gizmos.AnchorMaxColor.ToFloat4();
            return _settings.Gizmos.CenterColor.ToFloat4();
        }

        private List<GizmoHandleInstance> BuildPointHandle(ObjectId parentId, float2 origin, float2 unscale,
            AnchorPoint anchorPoint, float sizeMultiplier, float frameRotation, ref LevelState levelState)
        {
            var list = new List<GizmoHandleInstance>(5);

            var shaftXLayer = _layers.Get();
            var shaftX = _idPool.Get();
            _builder.AddInframeShape(shaftX, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildAxisShaft(origin, new float2(1f, 0f), unscale, shaftXLayer, sizeMultiplier, frameRotation),
                AxisColor(true, anchorPoint), ref levelState);
            list.Add(new GizmoHandleInstance(shaftX, GizmoHandlePart.ShaftX, anchorPoint, shaftXLayer));

            var headXLayer = _layers.Get();
            var headX = _idPool.Get();
            _builder.AddInframeShape(headX, parentId, true, ShapeId.Triangle.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildAxisArrowHead(origin, new float2(1f, 0f), unscale, headXLayer, sizeMultiplier, frameRotation),
                AxisColor(true, anchorPoint), ref levelState);
            list.Add(new GizmoHandleInstance(headX, GizmoHandlePart.AxisX, anchorPoint, headXLayer));

            var shaftYLayer = _layers.Get();
            var shaftY = _idPool.Get();
            _builder.AddInframeShape(shaftY, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildAxisShaft(origin, new float2(0f, 1f), unscale, shaftYLayer, sizeMultiplier, frameRotation),
                AxisColor(false, anchorPoint), ref levelState);
            list.Add(new GizmoHandleInstance(shaftY, GizmoHandlePart.ShaftY, anchorPoint, shaftYLayer));

            var headYLayer = _layers.Get();
            var headY = _idPool.Get();
            _builder.AddInframeShape(headY, parentId, true, ShapeId.Triangle.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildAxisArrowHead(origin, new float2(0f, 1f), unscale, headYLayer, sizeMultiplier, frameRotation),
                AxisColor(false, anchorPoint), ref levelState);
            list.Add(new GizmoHandleInstance(headY, GizmoHandlePart.AxisY, anchorPoint, headYLayer));

            var centerLayer = _layers.Get();
            var center = _idPool.Get();
            _builder.AddInframeShape(center, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildCenterHandle(origin, unscale, centerLayer, sizeMultiplier, frameRotation),
                CenterColor(anchorPoint), ref levelState);
            list.Add(new GizmoHandleInstance(center, GizmoHandlePart.Center, anchorPoint, centerLayer));

            return list;
        }

        private void UpdatePointHandle(List<GizmoHandleInstance> handles, float2 origin, float2 unscale,
            float sizeMultiplier, float frameRotation, ref LevelState levelState)
        {
            if (handles.Count < 5) return;

            // Fixed creation order from BuildPointHandle: shaftX, headX, shaftY, headY, center.
            levelState.Instances.SetInframe(handles[0].InframeId,
                GizmosShapeFactory.BuildAxisShaft(origin, new float2(1f, 0f), unscale, handles[0].Layer, sizeMultiplier, frameRotation));
            levelState.Instances.SetInframe(handles[1].InframeId,
                GizmosShapeFactory.BuildAxisArrowHead(origin, new float2(1f, 0f), unscale, handles[1].Layer, sizeMultiplier, frameRotation));
            levelState.Instances.SetInframe(handles[2].InframeId,
                GizmosShapeFactory.BuildAxisShaft(origin, new float2(0f, 1f), unscale, handles[2].Layer, sizeMultiplier, frameRotation));
            levelState.Instances.SetInframe(handles[3].InframeId,
                GizmosShapeFactory.BuildAxisArrowHead(origin, new float2(0f, 1f), unscale, handles[3].Layer, sizeMultiplier, frameRotation));
            levelState.Instances.SetInframe(handles[4].InframeId,
                GizmosShapeFactory.BuildCenterHandle(origin, unscale, handles[4].Layer, sizeMultiplier, frameRotation));
        }

        // ==================== Rotation ====================

        private List<GizmoHandleInstance> BuildRingHandle(ObjectId parentId, float2 origin, float2 unscale,
            float sizeMultiplier, ref LevelState levelState)
        {
            var list = new List<GizmoHandleInstance>(1);

            var layer = _layers.Get();
            var ring = _idPool.Get();
            _builder.AddInframeShape(ring, parentId, true, ShapeId.Circle.T16, ShapeId.Null,
                GizmosShapeFactory.BuildRotationRing(origin, unscale, layer, sizeMultiplier),
                _settings.Gizmos.RotationColor.ToFloat4(), ref levelState);
            list.Add(new GizmoHandleInstance(ring, GizmoHandlePart.Ring, AnchorPoint.None, layer));

            return list;
        }

        private void UpdateRingHandle(List<GizmoHandleInstance> handles, float2 origin, float2 unscale,
            float sizeMultiplier, ref LevelState levelState)
        {
            if (handles.Count == 0) return;
            levelState.Instances.SetInframe(handles[0].InframeId,
                GizmosShapeFactory.BuildRotationRing(origin, unscale, handles[0].Layer, sizeMultiplier));
        }

        // ==================== Scale / Size (shared shape - cube tips instead of triangle heads) ====================

        private List<GizmoHandleInstance> BuildScaleHandle(ObjectId parentId, float2 origin, float2 unscale,
            float sizeMultiplier, ref LevelState levelState)
        {
            var list = new List<GizmoHandleInstance>(5);

            var shaftXLayer = _layers.Get();
            var shaftX = _idPool.Get();
            _builder.AddInframeShape(shaftX, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildScaleShaft(origin, new float2(1f, 0f), unscale, shaftXLayer, sizeMultiplier),
                _settings.Gizmos.AxisXColor.ToFloat4(), ref levelState);
            list.Add(new GizmoHandleInstance(shaftX, GizmoHandlePart.ShaftX, AnchorPoint.None, shaftXLayer));

            var boxXLayer = _layers.Get();
            var boxX = _idPool.Get();
            _builder.AddInframeShape(boxX, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildScaleHandleBox(origin, new float2(1f, 0f), unscale, boxXLayer, sizeMultiplier),
                _settings.Gizmos.AxisXColor.ToFloat4(), ref levelState);
            list.Add(new GizmoHandleInstance(boxX, GizmoHandlePart.AxisX, AnchorPoint.None, boxXLayer));

            var shaftYLayer = _layers.Get();
            var shaftY = _idPool.Get();
            _builder.AddInframeShape(shaftY, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildScaleShaft(origin, new float2(0f, 1f), unscale, shaftYLayer, sizeMultiplier),
                _settings.Gizmos.AxisYColor.ToFloat4(), ref levelState);
            list.Add(new GizmoHandleInstance(shaftY, GizmoHandlePart.ShaftY, AnchorPoint.None, shaftYLayer));

            var boxYLayer = _layers.Get();
            var boxY = _idPool.Get();
            _builder.AddInframeShape(boxY, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildScaleHandleBox(origin, new float2(0f, 1f), unscale, boxYLayer, sizeMultiplier),
                _settings.Gizmos.AxisYColor.ToFloat4(), ref levelState);
            list.Add(new GizmoHandleInstance(boxY, GizmoHandlePart.AxisY, AnchorPoint.None, boxYLayer));

            var centerLayer = _layers.Get();
            var center = _idPool.Get();
            _builder.AddInframeShape(center, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                GizmosShapeFactory.BuildScaleCenterHandle(origin, unscale, centerLayer, sizeMultiplier),
                _settings.Gizmos.CenterColor.ToFloat4(), ref levelState);
            list.Add(new GizmoHandleInstance(center, GizmoHandlePart.Center, AnchorPoint.None, centerLayer));

            return list;
        }

        private void UpdateScaleHandle(List<GizmoHandleInstance> handles, float2 origin, float2 unscale,
            float sizeMultiplier, ref LevelState levelState)
        {
            if (handles.Count < 5) return;

            levelState.Instances.SetInframe(handles[0].InframeId,
                GizmosShapeFactory.BuildScaleShaft(origin, new float2(1f, 0f), unscale, handles[0].Layer, sizeMultiplier));
            levelState.Instances.SetInframe(handles[1].InframeId,
                GizmosShapeFactory.BuildScaleHandleBox(origin, new float2(1f, 0f), unscale, handles[1].Layer, sizeMultiplier));
            levelState.Instances.SetInframe(handles[2].InframeId,
                GizmosShapeFactory.BuildScaleShaft(origin, new float2(0f, 1f), unscale, handles[2].Layer, sizeMultiplier));
            levelState.Instances.SetInframe(handles[3].InframeId,
                GizmosShapeFactory.BuildScaleHandleBox(origin, new float2(0f, 1f), unscale, handles[3].Layer, sizeMultiplier));
            levelState.Instances.SetInframe(handles[4].InframeId,
                GizmosShapeFactory.BuildScaleCenterHandle(origin, unscale, handles[4].Layer, sizeMultiplier));
        }

        // ==================== Anchors (two independent Position-shaped points) ====================

        // An anchor is a point on the PARENT's rect, the space GizmosInputService's drag normalizes
        // against; a handle on the object's own rect leaves the cursor once the object is mirrored.

        private static float2 AnchorMinOffset(RectTransform2D transform, RectTransform2D parent) =>
            GizmosMath.AnchorHandleLocal(transform, parent, transform.anchorMin);

        private const float AnchorOverlapNudge = 0.2f;

        /// <summary> Turns the anchor arrows from the object's axes onto the parent's, the axes
        /// GizmosInputService constrains an anchor drag along. </summary>
        private static float AnchorFrameRotation(RectTransform2D transform, RectTransform2D parent)
            => parent.rotation - transform.rotation;

        /// <summary> The max handle, nudged along the parent's X while it would cover the min one. </summary>
        private static float2 AnchorMaxOffset(RectTransform2D transform, RectTransform2D parent, float sizeMultiplier)
        {
            var overlap = math.distance(parent.GetAlignmentPoint(transform.anchorMin),
                parent.GetAlignmentPoint(transform.anchorMax)) < 1e-4f;
            var nudge = overlap
                ? new float2(AnchorOverlapNudge * sizeMultiplier, 0f).RotateVector(parent.rotation)
                : float2.zero;
            return GizmosMath.AnchorHandleLocal(transform, parent, transform.anchorMax, nudge);
        }

        private List<GizmoHandleInstance> BuildAnchorsHandles(ObjectId parentId, RectTransform2D transform,
            RectTransform2D parent, float2 unscale, float sizeMultiplier, ref LevelState levelState)
        {
            var list = new List<GizmoHandleInstance>(10);
            var frame = AnchorFrameRotation(transform, parent);
            list.AddRange(BuildPointHandle(parentId, AnchorMinOffset(transform, parent), unscale, AnchorPoint.Min,
                sizeMultiplier, frame, ref levelState));
            list.AddRange(BuildPointHandle(parentId, AnchorMaxOffset(transform, parent, sizeMultiplier), unscale,
                AnchorPoint.Max, sizeMultiplier, frame, ref levelState));
            return list;
        }

        private void UpdateAnchorsHandles(List<GizmoHandleInstance> handles, RectTransform2D transform,
            RectTransform2D parent, float2 unscale, float sizeMultiplier, ref LevelState levelState)
        {
            if (handles.Count < 10) return;

            var minHandles = handles.GetRange(0, 5);
            var maxHandles = handles.GetRange(5, 5);
            var frame = AnchorFrameRotation(transform, parent);
            UpdatePointHandle(minHandles, AnchorMinOffset(transform, parent), unscale, sizeMultiplier, frame,
                ref levelState);
            UpdatePointHandle(maxHandles, AnchorMaxOffset(transform, parent, sizeMultiplier), unscale,
                sizeMultiplier, frame, ref levelState);
        }

        // ==================== Cleanup ====================

        private void DestroyHandles(List<GizmoHandleInstance> handles, ref LevelState levelState)
        {
            foreach (var handle in handles)
            {
                _builder.RemoveInframeShape(handle.InframeId, ref levelState);
                _idPool.Return(handle.InframeId);
                _layers.Release(handle.Layer);
            }
        }
    }
}