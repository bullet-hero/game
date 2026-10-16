using System;
using System.Collections.Generic;
using System.Diagnostics;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils.Performance;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using Unity.Mathematics;
using VContainer;

namespace BH.Services.Shared.Performance
{
    // Frames are built the way AgentFrameProbe builds them: a second build beside the live player, sound
    // because every Build completes on the main thread. Allocated on first use, kept for the session.

    /// <summary> Measures what a level demands: the SDK's exact counts plus the on-screen area of its shapes,
    /// sampled at <see cref="PerformanceRules.AreaSamplesPerSecond"/>, reduced to the Pareto front. Main
    /// thread only. </summary>
    public sealed class LevelDemandAnalyzer : IDisposable
    {
        private readonly LevelPlayer _player;
        private readonly LevelPlayerSettings _playerSettings;
        private readonly FrameCapacities _fallbackCapacities;
        private readonly Dictionary<ShapeId, ShapeFootprint> _footprints = new();

        // An avatar's effects carry the session clock they spawned on; time zero puts them in the future.
        private TimeData _inframe;

        private LevelFrameStateBuilder _builder;
        private LevelFrameState _frame;
        private bool _allocated;

        [Inject]
        public LevelDemandAnalyzer(LevelPlayer player, LevelPlayerSettings playerSettings)
        {
            _player = player;
            _playerSettings = playerSettings;
        }

        /// <summary> Without a live player, building into buffers of <paramref name="capacities"/>.
        /// </summary>
        public LevelDemandAnalyzer(LevelPlayerSettings playerSettings, FrameCapacities capacities)
        {
            _playerSettings = playerSettings;
            _fallbackCapacities = capacities;
        }

        /// <summary> The level's demand, ready for <see cref="LevelMeta.LevelDemand"/>; null when the level
        /// or its state is not there to measure. </summary>
        /// <param name="inframe"> The session clock the state's inframe objects were spawned on. </param>
        public LevelDemand Analyze(Level level, ref LevelState state, TimeData inframe)
        {
            if (level?.Settings == null || !state.Initialized) return null;
            return Reduce(MeasureWindows(level, ref state, inframe));
        }

        /// <summary> Starts a measurement that <see cref="Step"/> finishes a slice at a time; null when the
        /// level or its state is not there to measure. The counts are taken here, in one go. </summary>
        /// <param name="inframe"> The session clock the state's inframe objects were spawned on. </param>
        public DemandMeasurement Begin(Level level, ref LevelState state, TimeData inframe)
            => level?.Settings == null || !state.Initialized ? null : BeginUnchecked(level, ref state, inframe);

        /// <summary> Samples the area until <paramref name="budgetMs"/> has passed, at least one frame; true
        /// once the measurement is finished and <see cref="DemandMeasurement.Windows"/> complete. </summary>
        public bool Step(DemandMeasurement measurement, ref LevelState state, double budgetMs)
        {
            if (measurement.IsDone) return true;

            _inframe = measurement.Inframe;
            var watch = Stopwatch.StartNew();
            do
            {
                Sample(measurement, ref state, measurement.NextSample++);
            } while (!measurement.IsDone && watch.Elapsed.TotalMilliseconds < budgetMs);

            if (measurement.IsDone) measurement.Finish();
            return measurement.IsDone;
        }

        /// <summary> Every window, unreduced: the counts of <see cref="LevelDemandCounter"/> with the area
        /// dimensions filled in. </summary>
        public List<float[]> AnalyzeWindows(Level level, ref LevelState state, TimeData inframe)
            => level?.Settings == null || !state.Initialized
                ? new List<float[]>()
                : MeasureWindows(level, ref state, inframe);

        /// <summary> Keeps the Pareto front of <paramref name="windows"/>, each with its start time.
        /// </summary>
        public static LevelDemand Reduce(List<float[]> windows)
        {
            var front = ParetoFront.Reduce(windows, PerformanceRules.MaxDemandWindows, out var exact, out var origins);

            var demand = new LevelDemand { Exact = exact };
            for (var i = 0; i < front.Count; i++)
                demand.Windows.Add(new DemandWindow(DemandWindows.Bounds(origins[i]).Start, front[i]));
            return demand;
        }

        // No Initialized check: a test builds its state by hand, which LevelState cannot mark.
        internal List<float[]> MeasureWindows(Level level, ref LevelState state, TimeData inframe = default)
        {
            var measurement = BeginUnchecked(level, ref state, inframe);
            Step(measurement, ref state, double.PositiveInfinity);
            return measurement.Windows;
        }

        // No Initialized check, as MeasureWindows.
        internal DemandMeasurement BeginUnchecked(Level level, ref LevelState state, TimeData inframe)
        {
            var shaders = state.ShapeInstances.Shaders;
            var windows = LevelDemandCounter.Count(level,
                shape => shaders.TryGetValue(shape.ObjectId, out var opaque) && opaque);
            _footprints.Clear();
            return new DemandMeasurement(level, windows, inframe);
        }

        /// <summary> The camera rect of the last built sample - what an area of 1 is. </summary>
        internal RectTransform2D LastCamera => _allocated ? _frame.FrameInstances.CameraTransform : default;

        public void Dispose()
        {
            if (!_allocated) return;

            _builder.Dispose();
            _frame.Dispose();
            _allocated = false;
        }

        private void Sample(DemandMeasurement measurement, ref LevelState state, int sample)
        {
            var time = (sample + 0.5d) / PerformanceRules.AreaSamplesPerSecond;
            Build(ref state, FrameUtils.ToFrame((float)time, measurement.Fps));
            Measure(ref state, out var transparentArea, out var opaqueArea);
            measurement.Add(time, transparentArea, opaqueArea);
        }

        private void Measure(ref LevelState state, out double transparentArea, out double opaqueArea)
        {
            transparentArea = 0d;
            opaqueArea = 0d;

            ref var ids = ref _frame.FrameIds;
            ref var instances = ref _frame.FrameInstances;
            ref var shapes = ref _frame.FrameShapeInstances;
            var camera = instances.CameraTransform;
            var space = ids.ShapeSpace;

            for (var shapeIndex = 0; shapeIndex < space.ScheduleCount; shapeIndex++)
            {
                if (!space.IsLive(shapeIndex) || !shapes.ShapeVisibles[shapeIndex]) continue;

                var index = ids.ShapeIndex2Index[shapeIndex];
                if (index == FrameIndex.Invalid || !instances.GlobalActiveMasks[index]) continue;

                var id = ids.Ids[index];
                if (id == ObjectId.Null || id.IsInframe()) continue;

                state.ShapeInstances.Shapes.TryGetValue(id, out var shapeId);
                var area = ScreenAreaMath.ShapeArea(Footprint(ref state, shapeId), instances.GlobalTransforms[index],
                    camera);

                if (state.ShapeInstances.Shaders.TryGetValue(id, out var isOpaque) && isOpaque) opaqueArea += area;
                else transparentArea += area;
            }
        }

        // What the renderer draws for an id with no triangles of its own is the unit quad.
        private ShapeFootprint Footprint(ref LevelState state, ShapeId shapeId)
        {
            if (_footprints.TryGetValue(shapeId, out var known)) return known;

            var footprint = ShapeFootprint.UnitQuad;
            if (shapeId.IsEnabled() && state.CompositeShapes.CompositeShapes.TryGetSlice(shapeId, out var slice)
                                    && slice.Length > 0)
            {
                var triangles = new float2[slice.Length * 3];
                for (var i = 0; i < slice.Length; i++)
                {
                    triangles[i * 3] = slice[i].point1;
                    triangles[i * 3 + 1] = slice[i].point2;
                    triangles[i * 3 + 2] = slice[i].point3;
                }

                footprint = new ShapeFootprint(triangles);
            }

            _footprints[shapeId] = footprint;
            return footprint;
        }

        private void Build(ref LevelState state, int frame)
        {
            EnsureAllocated();

            var time = FrameUtils.ToTime(frame, state.Settings.Framerate);
            var data = new FrameData(time, frame, false, 1f, _inframe);
            _builder.Build(ref _frame, ref state, data);

            // As LevelPlayer.Simulate: grow once and build again; what still does not fit is dropped.
            if (_frame.FrameIds.HasOverflow && TryGrow())
                _builder.Build(ref _frame, ref state, data);
        }

        private void EnsureAllocated()
        {
            if (_allocated) return;

            var capacities = _player != null ? _player.Capacities : _fallbackCapacities;
            _builder = new LevelFrameStateBuilder(_playerSettings);
            _frame = new LevelFrameState(_playerSettings.Resolve(capacities));
            _allocated = true;
        }

        private bool TryGrow()
        {
            ref var ids = ref _frame.FrameIds;
            var required = new FrameCapacities(
                ids.RequiredInstanceCount,
                ids.RequiredShapeOpaqueCount,
                ids.RequiredShapeTransparentCount,
                ids.RequiredEffectInstanceCount,
                ids.RequiredTextInstanceCount,
                ids.RequiredAudioTrackCount);

            var target = _playerSettings.Resolve(FrameCapacities.Scale(required, _playerSettings.GrowthFactor));
            return _frame.EnsureCapacity(target).Any;
        }
    }
}