using System;
using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Mathematics;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Owns the render objects for every active marching-ants dash used by selection/camera
    /// overlays. Dash geometry (position/rotation/size) is recomputed on every Create/UpdateTransform
    /// call from a continuously-sliding offset (PlayData.timeInframe * MarchingLineSpeed), so the
    /// pattern crawls smoothly instead of popping between discrete positions - only the first and
    /// last dash of a line are ever narrower than a full step, clipped by that offset and/or the
    /// line's own endpoints. Tick() re-evaluates which dashes are colorA vs colorB the same way,
    /// which is what makes the pattern's color alternation crawl too, without any UV-tiling/shader
    /// support.
    /// </summary>
    public class MarchingLinesPool : ITickable, IDisposable
    {
        private struct DashSlot
        {
            public ObjectId ObjectId; // IdRules.NullObjectId when the slot is free
            public int DashIndex;
            public float4 ColorA;
            public float4 ColorB;
            public float Layer; // shared by every dash of the same line, so they never clip into a DIFFERENT line's dashes
        }

        // Hands out ever-increasing layers on Create(), but a released layer (line destroyed) is
        // reused by NativePool before growing further, so the layer value doesn't drift upward
        // forever across a long editing session.
        private struct LayerPolicy : INativePoolPolicy<float>
        {
            public float NextLayer;

            public float Create()
            {
                var layer = NextLayer;
                NextLayer += ValueRules.MinLayerDelta;
                return layer;
            }
            public void OnGet(ref float value) { }
            public void OnRelease(ref float value) { }
            public void OnDestroy(ref float value) { }
        }

        private readonly InframeObjectIdPool _inframeObjectIdPool;
        private readonly LevelStateBuilder _builder;
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly EditorSettings _settings;

        private NativeBlockAllocator<DashSlot> _dashes;
        private NativePool<float, LayerPolicy> _layers;

        public MarchingLinesPool(InframeObjectIdPool inframeObjectIdPool, LevelStateBuilder builder,
            GameData gameData, PlayData playData, EditorSettings settings)
        {
            _inframeObjectIdPool = inframeObjectIdPool;
            _builder = builder;
            _gameData = gameData;
            _playData = playData;
            _settings = settings;

            _dashes = new NativeBlockAllocator<DashSlot>(settings.MarchingLinePoolCapacity, Allocator.Persistent);
            _layers = new NativePool<float, LayerPolicy>(
                new LayerPolicy { NextLayer = ValueRules.MaxLayer / 2f + ValueRules.MinLayerDelta },
                settings.MarchingLinePoolCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            _dashes.Dispose();
            _layers.Dispose();
        }

        public void Tick()
        {
            if (!_playData.playInframe || _dashes.Capacity == 0) return;

            ref var levelState = ref _gameData.LevelState;
            var phase = CurrentPhaseStep();

            var data = _dashes.AsArray();
            for (var i = 0; i < data.Length; i++)
            {
                var slot = data[i];
                if (slot.ObjectId == ObjectId.Null) continue;

                var color = ((slot.DashIndex + phase) & 1) == 0 ? slot.ColorA : slot.ColorB;
                levelState.TextureInstances.ColorStates[slot.ObjectId, 0] = Color4X4KeyState.GetDefault(color);
            }
        }

        public MarchingLineChildrenHandle Create(ObjectId parentId, float2 pointA, float2 pointB,
            float thickness, float stepLength, float4 colorA, float4 colorB, ref LevelState levelState)
        {
            var layout = new DashLayout(pointA, pointB, stepLength, CurrentOffset(stepLength));
            var segment = _dashes.Allocate(layout.Count);
            var phase = CurrentPhaseStep();

            var layer = _layers.Get();

            for (var i = 0; i < layout.Count; i++)
            {
                var (a, b) = layout.GetSpan(i);

                var objectId = _inframeObjectIdPool.Get();
                _dashes.Set(segment, i, new DashSlot
                    { ObjectId = objectId, DashIndex = i, ColorA = colorA, ColorB = colorB, Layer = layer });

                var color = ((i + phase) & 1) == 0 ? colorA : colorB;
                _builder.AddInframeTexture(objectId, parentId, true,
                    TextureResourceId.Square, LineChildrenData.BuildTransform(a, b, thickness, layer), color, ref levelState);
            }

            return new MarchingLineChildrenHandle(segment);
        }

        public void UpdateTransform(ref MarchingLineChildrenHandle handle, ObjectId parentId, float2 pointA, float2 pointB,
            float thickness, float stepLength, float4 colorA, float4 colorB, ref LevelState levelState)
        {
            var layout = new DashLayout(pointA, pointB, stepLength, CurrentOffset(stepLength));
            if (layout.Count != handle.Segment.Length)
                Resize(ref handle, layout.Count, parentId, colorA, colorB, ref levelState);

            for (var i = 0; i < layout.Count; i++)
            {
                var (a, b) = layout.GetSpan(i);
                var slot = _dashes.Get(handle.Segment, i);
                levelState.Instances.SetInframe(slot.ObjectId, LineChildrenData.BuildTransform(a, b, thickness, slot.Layer));
            }
        }

        // Grows/shrinks a line's dash count WITHOUT tearing down and rebuilding every dash: dash
        // index i means the same stretch of the line regardless of total count (DashLayout.GetSpan
        // only depends on i, stepLength and the offset, never on the total length), so the shared
        // [0, min(oldCount, newCount)) dashes are just moved into the new segment as-is - no
        // Ids/Instances Add or Remove for them, only their transform gets refreshed right after by
        // the caller. Only the actual count DELTA is registered/unregistered with LevelState.
        private void Resize(ref MarchingLineChildrenHandle handle, int newCount, ObjectId parentId,
            float4 colorA, float4 colorB, ref LevelState levelState)
        {
            var oldSegment = handle.Segment;
            var oldCount = oldSegment.Length;
            var layer = _dashes.Get(oldSegment, 0).Layer;

            var newSegment = _dashes.Allocate(newCount); // allocate before freeing oldSegment, so they can't overlap
            var shared = math.min(oldCount, newCount);

            for (var i = 0; i < shared; i++)
                _dashes.Set(newSegment, i, _dashes.Get(oldSegment, i));

            if (newCount > oldCount)
            {
                for (var i = shared; i < newCount; i++)
                {
                    var objectId = _inframeObjectIdPool.Get();
                    _dashes.Set(newSegment, i, new DashSlot
                        { ObjectId = objectId, DashIndex = i, ColorA = colorA, ColorB = colorB, Layer = layer });

                    var color = (i & 1) == 0 ? colorA : colorB;
                    _builder.AddInframeTexture(objectId, parentId, true, TextureResourceId.Square,
                        LineChildrenData.BuildTransform(float2.zero, float2.zero, 0f, layer), color, ref levelState);
                }
            }
            else
            {
                for (var i = shared; i < oldCount; i++)
                {
                    var objectId = _dashes.Get(oldSegment, i).ObjectId;
                    _builder.RemoveInframeTexture(objectId, ref levelState);
                    _inframeObjectIdPool.Return(objectId);
                }
            }

            for (var i = 0; i < oldCount; i++)
                _dashes.Set(oldSegment, i, default);
            _dashes.Free(oldSegment);

            handle = new MarchingLineChildrenHandle(newSegment);
        }

        public void Destroy(ref MarchingLineChildrenHandle handle, ref LevelState levelState)
        {
            if (!handle.Segment.IsValid) return;

            var layer = _dashes.Get(handle.Segment, 0).Layer;

            for (var i = 0; i < handle.Segment.Length; i++)
            {
                var objectId = _dashes.Get(handle.Segment, i).ObjectId;
                _builder.RemoveInframeTexture(objectId, ref levelState);
                _inframeObjectIdPool.Return(objectId);
                _dashes.Set(handle.Segment, i, default);
            }

            _dashes.Free(handle.Segment);
            _layers.Release(layer);
            handle = default;
        }

        private float TotalPhase() => _playData.timeInframe * _settings.MarchingLineSpeed;
        private int CurrentPhaseStep() => (int)math.floor(TotalPhase());

        // Fractional position (world units, [0, stepLength)) within the current dash cell -
        // continuously sliding this is what makes the pattern crawl smoothly instead of popping
        // between discrete dash colors/positions every 1/MarchingLineSpeed seconds.
        private float CurrentOffset(float stepLength)
        {
            var totalPhase = TotalPhase();
            return (totalPhase - math.floor(totalPhase)) * math.max(stepLength, 0.0001f);
        }

        // Splits a line into dashes of `stepLength`, shifted by a continuous [0, stepLength)
        // offset so the pattern can slide smoothly. Only the first and last dash are ever a
        // different (narrower) length than stepLength - clipped by the offset and/or the line's
        // own endpoints; everything in between stays a full stepLength dash.
        private readonly struct DashLayout
        {
            private readonly float2 _pointA;
            private readonly float2 _direction;
            private readonly float _length;
            private readonly float _stepLength;
            private readonly float _firstLength;
            public readonly int Count;

            public DashLayout(float2 pointA, float2 pointB, float stepLength, float offset)
            {
                _pointA = pointA;
                var delta = pointB - pointA;
                _length = math.length(delta);
                _direction = _length > 1e-6f ? delta / _length : float2.zero;
                _stepLength = math.max(stepLength, 0.0001f);

                _firstLength = math.min(_stepLength - offset, _length);
                var remaining = _length - _firstLength;
                var fullMiddleCount = remaining > 0f ? (int)(remaining / _stepLength) : 0;
                var lastLength = remaining - fullMiddleCount * _stepLength;

                Count = math.max(1, 1 + fullMiddleCount + (lastLength > 1e-5f ? 1 : 0));
            }

            public (float2 pointA, float2 pointB) GetSpan(int index)
            {
                var start = index == 0 ? 0f : _firstLength + (index - 1) * _stepLength;
                var length = index == 0 ? _firstLength : _stepLength;
                var end = math.min(start + length, _length);

                return (_pointA + _direction * start, _pointA + _direction * end);
            }
        }
    }
}
