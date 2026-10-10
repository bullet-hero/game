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
    /// Hit-tests gizmo handles; a grab-drag-release becomes the usual OpKeyXxx operations. A drag writes
    /// live values into the native keyframe slot (no undo); only the release executes one.
    /// </summary>
    public class GizmosInputService : IInitializable, IDisposable
    {
        // Margins live on EditorSettings, not as consts: the right padding depends on real handle sizes.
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
            if (!mode.HasHandles()) return;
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
            // The magnet stays the switch, the grid only sets the STEP (half a cell, GridMath.SnapStep).
            // The cell is the zoom-resolved one via pure ResolveLevels, not read off GridOverlayService.
            // Docs/Editor/VIEWPORT_OVERLAYS.md, "Snapping".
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
                        localDelta = GizmosMath.SafeDivide(axisDirLocal.RotateVector(rotationSelf) * t,
                            parentTransform.scale);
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
                // Anchors normalize against the PARENT, never the object: an anchor edit resizes the
                // object, so the next pointer move would divide by another size and oscillate.
                // Pivot takes `self`: it lives in the object's own box.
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

        // Only Center and Ring reach the real-collider path (shafts are one combined rect, see TryHitTest).
        // Ring uses the filled Circle collider, not the drawn Circle_T16: the whole disc is grabbable.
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

        // Center/Ring is tested BEFORE the shafts for every object: the smaller target sits inside the
        // arrows' combined rect, so a click meant for the middle must win. AxisX/AxisY are never queried.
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

        // One rect covers the WHOLE arrow in the shaft's local space: thickness * hitSizeOffset.x across,
        // hitSizeOffset.y * thickness past the tip (covers the head), never behind the origin.
        // CollisionDetection.PointRectangle takes the rect CENTER, not a corner.
        private static bool TryHitShaft(float2 worldPosition, RectTransform2D transform,
            GizmoHandlePart shaftPart, HitTestConfig config) //, out string debug)
        {
            var localPoint = (worldPosition - transform.position).RotateVector(-transform.rotation);
            var isX = shaftPart == GizmoHandlePart.ShaftX;

            var length = math.abs(isX ? transform.scale.x : transform.scale.y);
            var thickness = math.abs(isX ? transform.scale.y : transform.scale.x);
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

        // Same pipeline as CollisionPointShapeJob: AABB early-out, then PointTriangle on the real collider.
        // Scale is inflated (config.colliderInflate): the authored preset is inset from the rendered quad.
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
            => GizmosOverlayService.ResolveParentTransform(objectId, ref levelFrameState, out _);
    }
}