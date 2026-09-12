using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Logging;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using VContainer.Unity;
using vertoker.CollisionDetection2D;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Hit-tests gizmo handles (GizmosOverlayService's own render objects) against raw pointer
    /// input (EditorInputCameraView) and turns a grab-drag-release gesture into exactly the
    /// keyframe operations the rest of the editor already uses (OpKeyXxx / OpKeyXxxValue - see
    /// GameEditor's Base/KeyframeOperation and KeyframeValueOperation).
    ///
    /// No custom "live override" render path is needed: while dragging, every tick writes the
    /// live value straight into the object's own native keyframe slot (bypassing the operation/
    /// undo system entirely, matching "dragging itself creates no operation") - the ordinary
    /// per-frame Simulate call then picks it up and both the object and GizmosOverlayService's
    /// handles move accordingly. Only on release does a real operation get executed.
    /// </summary>
    public class GizmosInputService : IInitializable, IDisposable
    {
        // Tunable hit-test margins, exposed on EditorSettings (GizmosHitTestConfig) instead of
        // hardcoded consts so the author can adjust feel without touching code - the exact right
        // amount of padding/margin depends on real handle sizes on screen (author's own testing),
        // not something derivable from the geometry alone.
        [Serializable]
        public struct HitTestConfig
        {
            public float2 hitSizeOffset;
            public float colliderInflate;

            public static HitTestConfig Default => new()
            {
                hitSizeOffset = new float2(3f, 3f),
                colliderInflate = 1.2f,
            };
        }

        private enum ValueKind
        {
            Float2,
            Float
        }

        private class ActiveDrag
        {
            public int PointerId;
            public ObjectId ObjectId;
            public GizmosMode Mode;
            public GizmoHandlePart Part;
            public AnchorPoint AnchorPoint;
            public KeyTrack Track;
            public ValueKind Kind;
            public int LocalFrame;
            public int NativeIndex;
            public EaseType Ease;
            public bool AddedKeyframe;
            public float2 StartWorldPosition;
            public float2 BaseFloat2;
            public float BaseFloat;
            public float2 CurrentFloat2;
            public float CurrentFloat;
        }

        private readonly EditorInputCameraView _inputCamera;
        private readonly GizmosModeService _gizmosMode;
        private readonly GridModeService _gridMode;
        private readonly GizmosOverlayService _overlay;
        private readonly PlayData _playData;
        private readonly GameData _gameData;
        private readonly LevelPlayer _player;
        private readonly OperationPool _operationPool;
        private readonly LevelEditor _levelEditor;
        private readonly EditorSettings _settings;
        private readonly CameraDragViewportSettings _cameraSettings;
        private readonly Camera _camera;

        private readonly CompositeDisposable _disposables = new();
        private ActiveDrag _activeDrag;

        /// <summary> Whether a handle is being dragged right now. Read by EditorAvatarService, which
        /// denies the preview avatar every input while a handle is held - see its own AllowInput. </summary>
        public bool IsDragging => _activeDrag != null;

        public GizmosInputService(EditorInputCameraView inputCamera, GizmosModeService gizmosMode,
            GridModeService gridMode, GizmosOverlayService overlay, PlayData playData,
            GameData gameData, LevelPlayer player, OperationPool operationPool, LevelEditor levelEditor,
            EditorSettings settings, CameraDragViewportSettings cameraSettings, Camera camera)
        {
            _inputCamera = inputCamera;
            _gizmosMode = gizmosMode;
            _gridMode = gridMode;
            _overlay = overlay;
            _playData = playData;
            _gameData = gameData;
            _player = player;
            _operationPool = operationPool;
            _levelEditor = levelEditor;
            _settings = settings;
            _cameraSettings = cameraSettings;
            _camera = camera;
        }

        public void Initialize()
        {
            _inputCamera.OnPointerDown.Subscribe(OnPointerDown).AddTo(_disposables);
            _inputCamera.OnPointerMove.Subscribe(OnPointerMove).AddTo(_disposables);
            _inputCamera.OnPointerUp.Subscribe(OnPointerUp).AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();

        // ==================== Grab ====================

        private void OnPointerDown(EditorInputCameraView.PointerWorldEvent e)
        {
            if (_activeDrag != null) return; // one drag at a time - no multitouch
            var mode = _gizmosMode.ActiveMode;
            if (mode == GizmosMode.None) return;
            if (!TryHitTest(e.WorldPosition, out var objectId, out var part, out var anchorPoint)) return;

            _inputCamera.ClaimPointer(e.PointerId);
            _playData.playLevel = false;

            var levelFrameState = _player.LevelFrameState;
            if (!levelFrameState.FrameIds.Id2Index.ContainsKey(objectId))
                return; // fell out of frame between the last overlay Tick and this click - cancel silently

            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(objectId, out var rectObject))
                return;

            var track = TrackFor(mode, anchorPoint);
            var kind = track == KeyTrack.Rotation ? ValueKind.Float : ValueKind.Float2;

            var clampedGlobalFrame = math.max(_playData.frameLevel, rectObject.Span.StartFrame);
            var localFrame = rectObject.Span.ToLocalFrame(clampedGlobalFrame);

            var addedKeyframe = false;
            var index = FindIndexByFrame(rectObject, track, localFrame, out var ease);

            if (index < 0)
            {
                var addOp = _operationPool.Get(KeyOperationTypes.GetStructural(track, rectObject));
                ((IKeyframeOperation)addOp).InitAdd(objectId, localFrame);
                _levelEditor.Execute(addOp, _gameData);
                addedKeyframe = true;

                index = FindIndexByFrame(rectObject, track, localFrame, out ease);
            }

            var drag = new ActiveDrag
            {
                PointerId = e.PointerId,
                ObjectId = objectId,
                Mode = mode,
                Part = part,
                AnchorPoint = anchorPoint,
                Track = track,
                Kind = kind,
                LocalFrame = localFrame,
                NativeIndex = index,
                Ease = ease,
                AddedKeyframe = addedKeyframe,
                StartWorldPosition = e.WorldPosition,
            };

            if (kind == ValueKind.Float2)
            {
                drag.BaseFloat2 = GetFloat2Value(rectObject, track, index);
                drag.CurrentFloat2 = drag.BaseFloat2;
            }
            else
            {
                drag.BaseFloat = GetFloatValue(rectObject, index);
                drag.CurrentFloat = drag.BaseFloat;
            }

            _activeDrag = drag;
        }

        // ==================== Drag ====================

        private void OnPointerMove(EditorInputCameraView.PointerWorldEvent e)
        {
            var drag = _activeDrag;
            if (drag == null || drag.PointerId != e.PointerId) return;

            var levelFrameState = _player.LevelFrameState;
            if (!levelFrameState.FrameIds.Id2Index.TryGetValue(drag.ObjectId, out var frameIndex)) return;
            var objectTransform = levelFrameState.FrameInstances.GlobalTransforms[frameIndex];

            var worldDelta = e.WorldPosition - drag.StartWorldPosition;
            var snapConfig = _settings.Gizmos.SnapConfig;
            var snap = _gizmosMode.SnapEnabled;
            // The magnet stays the switch; the grid only says how FAR apart the stops are. A visible
            // grid whose lines a drag ignored would be the more confusing of the two, so while it is
            // up the step is its own (half a cell - see GridMath.SnapStep), and the asset's tuned
            // constant is what applies when there is no grid to line up with.
            //
            // The cell is the one the ZOOM resolved, not the authored one, and it is resolved here
            // rather than read off GridOverlayService: ResolveLevels is pure, so two callers of it
            // cannot disagree, while a value published by whichever service ticked first can be a
            // frame stale. Which of the two decades a drag lines up with is the struct's own answer
            // (SnapCell) - the fine one while it still reads as a grid, the coarse one once it has
            // faded past half, so nothing ever snaps to lines the author cannot see.
            var positionStep = snapConfig.positionStep;
            if (_gridMode.Enabled)
            {
                var levels = GridMath.ResolveLevels(_gameData.Settings.GameEditor.Grid.Size,
                    _camera.orthographicSize, _cameraSettings.DefaultSize);
                if (levels.Drawable) positionStep = GridMath.SnapStep(levels.SnapCell);
            }

            switch (drag.Mode)
            {
                case GizmosMode.Position:
                {
                    var parentTransform = ResolveParentTransform(drag.ObjectId, ref levelFrameState);
                    float2 localDelta;
                    if (drag.Part == GizmoHandlePart.Center)
                    {
                        localDelta = GizmosMath.WorldDeltaToLocal(parentTransform, worldDelta);
                    }
                    else
                    {
                        var rotationSelf = objectTransform.rotation - parentTransform.rotation;
                        var isX = drag.Part == GizmoHandlePart.AxisX;
                        var axisDirLocal = isX ? new float2(1f, 0f) : new float2(0f, 1f);
                        var axisDirWorld = axisDirLocal.RotateVector(objectTransform.rotation);
                        var t = math.dot(worldDelta, axisDirWorld);
                        localDelta = axisDirLocal.RotateVector(rotationSelf) * t / parentTransform.scale;
                    }

                    var value = drag.BaseFloat2 + localDelta;
                    drag.CurrentFloat2 = snap ? GizmosMath.SnapFloat2(value, positionStep) : value;
                    break;
                }
                case GizmosMode.Rotation:
                {
                    var center = objectTransform.position;
                    var angleNow = math.atan2(e.WorldPosition.y - center.y, e.WorldPosition.x - center.x);
                    var angleStart = math.atan2(drag.StartWorldPosition.y - center.y,
                        drag.StartWorldPosition.x - center.x);
                    var value = drag.BaseFloat + (angleNow - angleStart);
                    drag.CurrentFloat =
                        snap ? GizmosMath.SnapAngleRadians(value, snapConfig.rotationRadiansStep) : value;
                    break;
                }
                case GizmosMode.Scale:
                case GizmosMode.Size:
                {
                    float2 delta2;
                    if (drag.Part == GizmoHandlePart.Center)
                    {
                        var upDir = new float2(0f, 1f).RotateVector(objectTransform.rotation);
                        var uniform = math.dot(worldDelta, upDir);
                        delta2 = new float2(uniform, uniform);
                    }
                    else
                    {
                        var isX = drag.Part is GizmoHandlePart.AxisX or GizmoHandlePart.ShaftX;
                        var axisDir = isX ? new float2(1f, 0f) : new float2(0f, 1f);
                        var worldAxisDir = axisDir.RotateVector(objectTransform.rotation);
                        var axisDelta = math.dot(worldDelta, worldAxisDir);
                        delta2 = isX ? new float2(axisDelta, 0f) : new float2(0f, axisDelta);
                    }

                    var value = drag.BaseFloat2 + delta2;
                    drag.CurrentFloat2 = snap ? GizmosMath.SnapFloat2(value, snapConfig.scaleStep) : value;
                    break;
                }
                case GizmosMode.Pivot:
                {
                    var deltaNorm = ConstrainToAxis(GizmosMath.WorldDeltaToPivotDelta(objectTransform, worldDelta),
                        drag.Part);
                    var value = drag.BaseFloat2 + deltaNorm;
                    drag.CurrentFloat2 = snap ? GizmosMath.SnapFloat2(value, snapConfig.anchorPivotStep) : value;
                    break;
                }
                // ANCHORS ARE NORMALIZED AGAINST THE PARENT, NEVER AGAINST THE OBJECT, and handing
                // this the object's own transform was a feedback loop rather than merely a wrong
                // scale: an anchor edit RESIZES the object it is on, so the next pointer move divided
                // the same world delta by a different size and landed somewhere else - the value
                // oscillated on every mouse move while still settling near the right place on
                // release. `WorldDeltaToAnchorDelta`'s parameter is named `parent` for this reason;
                // Pivot below is the one that genuinely takes `self`, since a pivot is defined inside
                // the object's own rotated box.
                case GizmosMode.Anchors:
                {
                    var anchorParent = ResolveParentTransform(drag.ObjectId, ref levelFrameState);
                    var deltaNorm = ConstrainToAxis(GizmosMath.WorldDeltaToAnchorDelta(anchorParent, worldDelta),
                        drag.Part);
                    var value = drag.BaseFloat2 + deltaNorm;
                    drag.CurrentFloat2 = snap ? GizmosMath.SnapFloat2(value, snapConfig.anchorPivotStep) : value;
                    break;
                }
            }

            var framerate = _gameData.Level.Settings.Fps;
            var time = FrameUtils.ToTime(drag.LocalFrame, framerate);
            ref var levelState = ref _gameData.LevelState;

            if (drag.Kind == ValueKind.Float2)
            {
                var state = new Float2KeyState(drag.CurrentFloat2, drag.LocalFrame, time, drag.Ease);
                WriteFloat2State(drag.Track, drag.ObjectId, drag.NativeIndex, state, ref levelState);
            }
            else
            {
                var state = new FloatKeyState(drag.CurrentFloat, drag.LocalFrame, time, drag.Ease);
                levelState.Instances.Rotations.SetElement(drag.ObjectId, drag.NativeIndex, state);
            }
        }

        private static float2 ConstrainToAxis(float2 delta, GizmoHandlePart part) => part switch
        {
            GizmoHandlePart.AxisX or GizmoHandlePart.ShaftX => new float2(delta.x, 0f),
            GizmoHandlePart.AxisY or GizmoHandlePart.ShaftY => new float2(0f, delta.y),
            _ => delta,
        };

        // ==================== Release ====================

        private void OnPointerUp(EditorInputCameraView.PointerWorldEvent e)
        {
            var drag = _activeDrag;
            if (drag == null || drag.PointerId != e.PointerId) return;
            _activeDrag = null;

            var noChange = drag.Kind == ValueKind.Float2
                ? !math.any(drag.CurrentFloat2 != drag.BaseFloat2)
                : drag.CurrentFloat.Equals(drag.BaseFloat);

            if (noChange)
            {
                if (drag.AddedKeyframe)
                    _levelEditor.Undo(_gameData);
                return;
            }

            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(drag.ObjectId, out var rectObject)) return;

            var keyframe = drag.Kind == ValueKind.Float2
                ? BuildFinalKeyframe(drag.Track, drag.LocalFrame, drag.Ease, drag.CurrentFloat2)
                : new AngleKey(new FloatValue(drag.CurrentFloat), drag.LocalFrame, drag.Ease);

            var valueOp = _operationPool.Get(KeyOperationTypes.GetValue(drag.Track, rectObject));
            ((IKeyframeValueOperation)valueOp).Init(drag.ObjectId, drag.LocalFrame, keyframe);
            _levelEditor.Execute(valueOp, _gameData);
        }

        // ==================== Hit-testing ====================

        // Only Center and Ring ever reach the precise real-collider path below - ShaftX/ShaftY/
        // AxisX/AxisY are all covered by the one combined arrow rect instead (see TryHitTest).
        // Ring uses the plain filled Circle collider, not the thin Circle_T16 it's drawn with -
        // the whole disc is grabbable, not just a thin band near the rendered ring (visual is
        // untouched, this only affects what counts as a hit).
        private static ShapeId ColliderIdFor(GizmoHandlePart part)
            => part == GizmoHandlePart.Ring ? ShapeId.Circle.Fill : ShapeId.Square.Fill;

        // Grabbing a shaft behaves exactly like grabbing its own head/box - translate the part
        // before it's ever seen by the drag/track logic below.
        private static GizmoHandlePart ResolveGrabbedPart(GizmoHandlePart part) => part switch
        {
            GizmoHandlePart.ShaftX => GizmoHandlePart.AxisX,
            GizmoHandlePart.ShaftY => GizmoHandlePart.AxisY,
            _ => part,
        };

        // Center/Ring is checked in its own pass BEFORE the axis shafts, for every object - Center
        // is the smaller, more precise target that visually sits "inside" the arrows' own combined
        // rect footprint (see TryHitShaft), so a click meant for the middle should always resolve to
        // it rather than to whichever shaft's rect happens to also reach that far in. AxisX/AxisY
        // are never queried at all (covered entirely by their own ShaftX/ShaftY's combined rect).
        private bool TryHitTest(float2 worldPosition, out ObjectId objectId,
            out GizmoHandlePart part, out AnchorPoint anchorPoint)
        {
            var levelFrameState = _player.LevelFrameState;
            ref var levelState = ref _gameData.LevelState;
            var config = _settings.Gizmos.HitTestConfig;

            foreach (var pair in _overlay.ActiveHandles)
            foreach (var handle in pair.Value)
            {
                if (handle.Part is not (GizmoHandlePart.Center or GizmoHandlePart.Ring)) continue;
                if (!TryHitHandle(pair.Key, handle, worldPosition, config, ref levelFrameState, ref levelState,
                        out objectId, out part, out anchorPoint)) continue;
                return true;
            }

            foreach (var pair in _overlay.ActiveHandles)
            foreach (var handle in pair.Value)
            {
                if (handle.Part is not (GizmoHandlePart.ShaftX or GizmoHandlePart.ShaftY)) continue;
                if (!TryHitHandle(pair.Key, handle, worldPosition, config, ref levelFrameState, ref levelState,
                        out objectId, out part, out anchorPoint)) continue;
                return true;
            }

            // BHLogger.Log($"no handle hit at ({worldPosition.x:F2},{worldPosition.y:F2})");
            objectId = default;
            part = default;
            anchorPoint = default;
            return false;
        }

        private static bool TryHitHandle(ObjectId ownerId, GizmoHandleInstance handle, float2 worldPosition,
            HitTestConfig config, ref LevelFrameState levelFrameState, ref LevelState levelState,
            out ObjectId objectId, out GizmoHandlePart part, out AnchorPoint anchorPoint)
        {
            objectId = default;
            part = default;
            anchorPoint = default;

            if (!levelFrameState.FrameIds.Id2Index.TryGetValue(handle.InframeId, out var frameIndex))
            {
                BHLogger.Log($"skip {ownerId} {handle.Part}: inframe id {handle.InframeId} not in current frame");
                return false;
            }

            var transform = levelFrameState.FrameInstances.GlobalTransforms[frameIndex];

            var hit = handle.Part is GizmoHandlePart.ShaftX or GizmoHandlePart.ShaftY
                ? TryHitShaft(worldPosition, transform, handle.Part, config) //, out var debug)
                : TryHitCollider(worldPosition, transform, handle.Part, config, ref levelState); //, out debug);

            if (!hit)
            {
                // BHLogger.Log($"miss {ownerId} {handle.Part}: {debug}");
                return false;
            }

            part = ResolveGrabbedPart(handle.Part);
            // BHLogger.Log($"HIT {ownerId} {handle.Part} -> {part}: {debug}");
            objectId = ownerId;
            anchorPoint = handle.AnchorPoint;
            return true;
        }

        // Combined rect covering the WHOLE arrow (shaft + its own head/box - AxisX/AxisY are never
        // tested separately, see TryHitTest) in the shaft's own axis-aligned local space (transform.
        // rotation here is only ever the parent/object's own composed rotation, never an extra local
        // one - see GizmosShapeFactory.BuildShaftTransform). "along" is the length axis (local X for
        // ShaftX, local Y for ShaftY), "across" is the thickness axis (the other one). Width across
        // is the shaft's own thickness times config.hitSizeOffset.x (padding - the rendered shaft is
        // only ~0.1-0.12 world units thick, a couple screen pixels, effectively unclickable at exact
        // size). Length extends past the shaft's own tip (config.hitSizeOffset.y times thickness) so
        // the head/box sitting there is fully covered too - never extends on the origin side.
        //
        // CollisionDetection.PointRectangle(px, py, rx, ry, rw, rh) takes (rx, ry) as the rect's
        // CENTER, not a corner (px in [rx-rw/2, rx+rw/2]) - passing the corner there (as an earlier
        // version of this method did) silently shifted the whole test rect by half its own size,
        // which is why clicks that were visibly inside the drawn arrow were still logged as misses.
        private static bool TryHitShaft(float2 worldPosition, RectTransform2D transform,
            GizmoHandlePart shaftPart, HitTestConfig config) //, out string debug)
        {
            var localPoint = (worldPosition - transform.position).RotateVector(-transform.rotation);
            var isX = shaftPart == GizmoHandlePart.ShaftX;

            var length = isX ? transform.scale.x : transform.scale.y;
            var thickness = isX ? transform.scale.y : transform.scale.x;
            var halfWidth = thickness * 0.5f * config.hitSizeOffset.x;
            var margin = thickness * config.hitSizeOffset.y;

            // Rect spans [-halfLength, +halfLength+margin] along the arrow (origin side exact, tip
            // side extended) and [-halfWidth, +halfWidth] across it - center = midpoint of each span.
            var rectW = isX ? length + margin : halfWidth * 2f;
            var rectH = isX ? halfWidth * 2f : length + margin;
            var centerAlong = margin * 0.5f; // midpoint of [-length/2, length/2+margin]
            var rectX = isX ? centerAlong : 0f;
            var rectY = isX ? 0f : centerAlong;

            var hit = CollisionDetection.PointRectangle(localPoint.x, localPoint.y, rectX, rectY, rectW, rectH);
            // debug = $"local=({localPoint.x:F3},{localPoint.y:F3}) center=({rectX:F3},{rectY:F3}) size=({rectW:F3},{rectH:F3})";
            return hit;
        }

        // Same pipeline every real texture object uses for click-testing (CollisionPointShapeJob):
        // cheap AABB early-out, then PointTriangle against the shape's real collider triangles
        // (CollisionUtils.LocalToGlobalFast) - only Center/Ring ever reach this (ShaftX/ShaftY/
        // AxisX/AxisY are all covered by TryHitShaft's combined rect instead, see TryHitTest).
        // Scale is inflated (config.colliderInflate) so the clickable region is a bit larger than
        // the exact authored collider preset (which is intentionally inset a bit versus the
        // rendered quad for real gameplay collision).
        private static bool TryHitCollider(float2 worldPosition, RectTransform2D transform,
            GizmoHandlePart part, HitTestConfig config, ref LevelState levelState) //, out string debug)
        {
            transform.scale *= config.colliderInflate;

            var aabb = transform.GetAABB();
            if (!aabb.Contains(worldPosition))
            {
                // debug = $"outside AABB min=({aabb.Min.x:F2},{aabb.Min.y:F2}) max=({aabb.Max.x:F2},{aabb.Max.y:F2}) point=({worldPosition.x:F2},{worldPosition.y:F2})";
                return false;
            }

            var colliderId = ColliderIdFor(part);
            if (!levelState.CompositeShapes.CompositeShapes.TryGetSlice(colliderId, out var triangles))
            {
                // debug = $"no collider triangles for {colliderId}";
                return false;
            }

            math.sincos(transform.rotation, out var sin, out var cos);
            var hit = false;
            foreach (var triangle in triangles)
            {
                var globalTriangle = transform.LocalToGlobalFast(triangle, sin, cos);
                hit = CollisionDetection.PointTriangle(worldPosition.x, worldPosition.y,
                    globalTriangle.point1.x, globalTriangle.point1.y,
                    globalTriangle.point2.x, globalTriangle.point2.y,
                    globalTriangle.point3.x, globalTriangle.point3.y);
                if (hit) break;
            }

            // debug = hit ? $"{colliderId}" : $"inside AABB but no triangle hit ({colliderId}, {triangles.Length} tris)";
            return hit;
        }

        // ==================== Track / value plumbing ====================

        private static KeyTrack TrackFor(GizmosMode mode, AnchorPoint anchorPoint) => mode switch
        {
            GizmosMode.Position => KeyTrack.Position,
            GizmosMode.Rotation => KeyTrack.Rotation,
            GizmosMode.Scale => KeyTrack.Scale,
            GizmosMode.Size => KeyTrack.Size,
            GizmosMode.Pivot => KeyTrack.Pivot,
            GizmosMode.Anchors => anchorPoint == AnchorPoint.Min ? KeyTrack.AnchorMin : KeyTrack.AnchorMax,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
        };

        private static int FindIndexByFrame(RectObject obj, KeyTrack track, int frame, out EaseType ease)
        {
            switch (track)
            {
                case KeyTrack.Position: return FindIndexByFrame(obj.Positions, frame, out ease);
                case KeyTrack.Rotation: return FindIndexByFrame(obj.Rotations, frame, out ease);
                case KeyTrack.Scale: return FindIndexByFrame(obj.Scales, frame, out ease);
                case KeyTrack.Size: return FindIndexByFrame(obj.Sizes, frame, out ease);
                case KeyTrack.AnchorMin: return FindIndexByFrame(obj.AnchorsMin, frame, out ease);
                case KeyTrack.AnchorMax: return FindIndexByFrame(obj.AnchorsMax, frame, out ease);
                case KeyTrack.Pivot: return FindIndexByFrame(obj.Pivots, frame, out ease);
                default: throw new ArgumentOutOfRangeException(nameof(track), track, null);
            }
        }

        private static int FindIndexByFrame<TKeyframe>(List<TKeyframe> list, int frame, out EaseType ease)
            where TKeyframe : IKeyframe
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].Frame != frame) continue;
                ease = list[i].Ease;
                return i;
            }

            ease = FrameRules.DefaultEase;
            return -1;
        }

        private static float2 GetFloat2Value(RectObject obj, KeyTrack track, int index) => track switch
        {
            KeyTrack.Position => ToFloat2(obj.Positions[index].Pos),
            KeyTrack.Scale => ToFloat2(obj.Scales[index].Scale),
            KeyTrack.Size => ToFloat2(obj.Sizes[index].Scale),
            KeyTrack.AnchorMin => ToFloat2(obj.AnchorsMin[index].Value),
            KeyTrack.AnchorMax => ToFloat2(obj.AnchorsMax[index].Value),
            KeyTrack.Pivot => ToFloat2(obj.Pivots[index].Value),
            _ => throw new ArgumentOutOfRangeException(nameof(track), track, null),
        };

        private static float2 ToFloat2(IVector2 value) =>
            value is Vector2Value v ? new float2(v.X, v.Y) : defaults.position;

        private static float GetFloatValue(RectObject obj, int index) => ToFloat(obj.Rotations[index].Angle);
        private static float ToFloat(IFloat value) => value is FloatValue v ? v.Value : defaults.rotation;

        private static IKeyframe BuildFinalKeyframe(KeyTrack track, int frame, EaseType ease, float2 value)
        {
            var vector = new Vector2Value(value.x, value.y);
            return track switch
            {
                KeyTrack.Position => new PosKey(vector, frame, ease),
                KeyTrack.Scale => new ScaKey(vector, frame, ease),
                KeyTrack.Size => new ScaKey(vector, frame, ease),
                KeyTrack.AnchorMin => new AlignmentKey(vector, frame, ease),
                KeyTrack.AnchorMax => new AlignmentKey(vector, frame, ease),
                KeyTrack.Pivot => new AlignmentKey(vector, frame, ease),
                _ => throw new ArgumentOutOfRangeException(nameof(track), track, null),
            };
        }

        private static void WriteFloat2State(KeyTrack track, ObjectId objectId, int index, Float2KeyState state,
            ref LevelState levelState)
        {
            switch (track)
            {
                case KeyTrack.Position: levelState.Instances.Positions.SetElement(objectId, index, state); break;
                case KeyTrack.Scale: levelState.Instances.Scales.SetElement(objectId, index, state); break;
                case KeyTrack.Size: levelState.Instances.Sizes.SetElement(objectId, index, state); break;
                case KeyTrack.AnchorMin: levelState.Instances.AnchorsMin.SetElement(objectId, index, state); break;
                case KeyTrack.AnchorMax: levelState.Instances.AnchorsMax.SetElement(objectId, index, state); break;
                case KeyTrack.Pivot: levelState.Instances.Pivots.SetElement(objectId, index, state); break;
            }
        }

        private static RectTransform2D ResolveParentTransform(ObjectId objectId, ref LevelFrameState levelFrameState)
        {
            var frameIds = levelFrameState.FrameIds;
            if (!frameIds.Id2Index.TryGetValue(objectId, out var index)) return RectTransform2D.Default;

            var parentFrameIndex = frameIds.ParentFrameIndexes[index];
            if (parentFrameIndex < 0) return RectTransform2D.Default;

            return levelFrameState.FrameInstances.GlobalTransforms[parentFrameIndex];
        }
    }
}