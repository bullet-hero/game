using System;
using BH.Core;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Jobs;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Owns the render objects for every active marching-ants dash used by selection/camera
    /// overlays. Callers describe a line (two points, thickness, dash step, two colors) through
    /// Create/UpdateTransform/Destroy and get back a MarchingLineChildrenHandle; the dashes it
    /// expands into are this class's business alone.
    ///
    /// Per-frame work is split deliberately: UpdateTransform only stores the line's own parameters
    /// (one struct write, however many dashes it has), and LateTick expands every line into dash
    /// transforms in MarchingDashesJob, off the main thread. That split is what keeps a large
    /// selection affordable - the main thread's cost scales with LINES, the parallel job's with
    /// dashes. Nothing here writes a dash transform on the main thread.
    /// </summary>
    public class MarchingLinesPool : ILateTickable, IDisposable
    {
        private readonly InframeObjectIdPool _inframeObjectIdPool;
        private readonly LevelStateBuilder _builder;
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly EditorSettings _settings;

        private NativeBlockAllocator<MarchingDashSlot> _dashes;
        private NativePool<float, LayerPolicy> _layers;

        // Line table. Rows are never compacted - a destroyed line's index goes on _freeLines and is
        // handed back out by the next Create, so a live handle's index can never be repointed at
        // someone else's line. Dead rows cost the job one IsAlive check each.
        private NativeList<MarchingLine> _lines;
        private NativeList<int> _freeLines;

        // The four DataVersions the resolved MarchingDashSlot indices were valid for. Any structural
        // change to any of those maps - our own Create/Destroy/Resize, an editor operation adding or
        // deleting a level object, a NativeListedHashMap auto-defragment - moves one of them and
        // costs one full re-resolve pass. Steady state (a selection held while the level plays)
        // moves none of them, which is the case this whole scheme is built for.
        private int _positionsVersion;
        private int _rotationsVersion;
        private int _sizesVersion;
        private int _colorsVersion;
        private bool _versionsInitialized;

        private int _lastPhaseStep = int.MinValue;

        public MarchingLinesPool(InframeObjectIdPool inframeObjectIdPool, LevelStateBuilder builder,
            GameData gameData, PlayData playData, EditorSettings settings)
        {
            _inframeObjectIdPool = inframeObjectIdPool;
            _builder = builder;
            _gameData = gameData;
            _playData = playData;
            _settings = settings;

            _dashes = new NativeBlockAllocator<MarchingDashSlot>(settings.World.MarchingLinePoolCapacity, Allocator.Persistent);
            _layers = new NativePool<float, LayerPolicy>(LayerPolicy.DefaultSelection,
                settings.World.MarchingLinePoolCapacity, Allocator.Persistent);

            _lines = new NativeList<MarchingLine>(settings.World.MarchingLinePoolCapacity, Allocator.Persistent);
            _freeLines = new NativeList<int>(settings.World.MarchingLinePoolCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            if (!_dashes.IsCreated) return;

            _dashes.Dispose();
            _layers.Dispose();
            _lines.Dispose();
            _freeLines.Dispose();
        }

        // LateTick, not Tick: every line's parameters have to be in before the job expands them, and
        // the services that write them (InframeSelectionService, InframeCameraRectService) are
        // ITickables of this same scope. Running this in Tick would flush one frame stale.
        public void LateTick()
        {
            // IsCreated first: VContainer disposes the scope's services while the PlayerLoop tick it
            // injected is still scheduled, so one more tick can land after Dispose() - reading
            // Capacity off the freed NativeList then throws (or reads freed memory in a build).
            if (!_dashes.IsCreated || !_playData.playInframe || _lines.Length == 0) return;

            ref var levelState = ref _gameData.LevelState;

            var phaseStep = CurrentPhaseStep();
            var writeColors = phaseStep != _lastPhaseStep;
            _lastPhaseStep = phaseStep;

            ApplyPhase(phaseStep);
            if (!TryResolveIndexes(ref levelState)) return;

            new MarchingDashesJob
            {
                Lines = _lines.AsArray(),
                Dashes = _dashes.AsArray(),
                Positions = levelState.Instances.Positions.AsDataArray(),
                Rotations = levelState.Instances.Rotations.AsDataArray(),
                Sizes = levelState.Instances.Sizes.AsDataArray(),
                Colors = levelState.ShapeInstances.ColorStates.AsDataArray(),
                WriteColors = writeColors,
            }.Schedule(_lines.Length, 1).Complete();
        }

        // The crawl offset is shared by every line (it is a function of time alone), so this is a
        // per-line write rather than something the job could derive itself only because each line
        // keeps its own copy for the job to read without touching shared state.
        private void ApplyPhase(int phaseStep)
        {
            for (var i = 0; i < _lines.Length; i++)
            {
                ref var line = ref _lines.ElementAt(i);
                if (!line.IsAlive) continue;

                line.Offset = CurrentOffset(line.StepLength);
                line.PhaseStep = phaseStep;
            }
        }

        /// <summary> Re-resolves every dash's direct storage indices if any backing map changed shape. </summary>
        /// <returns> False when the maps aren't usable at all, i.e. nothing should be written this frame. </returns>
        private bool TryResolveIndexes(ref LevelState levelState)
        {
            var positions = levelState.Instances.Positions;
            var rotations = levelState.Instances.Rotations;
            var sizes = levelState.Instances.Sizes;
            var colors = levelState.ShapeInstances.ColorStates;

            if (_versionsInitialized
                && _positionsVersion == positions.DataVersion
                && _rotationsVersion == rotations.DataVersion
                && _sizesVersion == sizes.DataVersion
                && _colorsVersion == colors.DataVersion)
                return true;

            var data = _dashes.AsArray();
            for (var i = 0; i < data.Length; i++)
            {
                var slot = data[i];
                if (slot.ObjectId == ObjectId.Null) continue;

                // A dash whose object isn't in the maps (mid-teardown) is left unresolved rather
                // than throwing - the job skips it and the next resolve picks it up.
                if (!positions.TryGetOffset(slot.ObjectId, out var positionIndex)
                    || !rotations.TryGetOffset(slot.ObjectId, out var rotationIndex)
                    || !sizes.TryGetOffset(slot.ObjectId, out var sizeIndex)
                    || !colors.TryGetOffset(slot.ObjectId, out var colorIndex))
                {
                    slot.PositionIndex = MarchingDashSlot.UnresolvedIndex;
                    data[i] = slot;
                    continue;
                }

                slot.PositionIndex = positionIndex;
                slot.RotationIndex = rotationIndex;
                slot.SizeIndex = sizeIndex;
                slot.ColorIndex = colorIndex;
                data[i] = slot;
            }

            _positionsVersion = positions.DataVersion;
            _rotationsVersion = rotations.DataVersion;
            _sizesVersion = sizes.DataVersion;
            _colorsVersion = colors.DataVersion;
            _versionsInitialized = true;
            return true;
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
                _dashes.Set(segment, i, NewSlot(objectId, i));

                var color = ((i + phase) & 1) == 0 ? colorA : colorB;
                _builder.AddInframeShape(objectId, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                    LineChildrenData.BuildTransform(a, b, thickness, layer), color, ref levelState);
            }

            return new MarchingLineChildrenHandle(AddLine(new MarchingLine
            {
                Segment = segment,
                ParentId = parentId,
                PointA = pointA,
                PointB = pointB,
                Thickness = thickness,
                StepLength = stepLength,
                Offset = CurrentOffset(stepLength),
                PhaseStep = phase,
                ColorA = colorA,
                ColorB = colorB,
                Layer = layer,
            }));
        }

        public void UpdateTransform(ref MarchingLineChildrenHandle handle, ObjectId parentId, float2 pointA, float2 pointB,
            float thickness, float stepLength, float4 colorA, float4 colorB, ref LevelState levelState)
        {
            if (!handle.IsValid) return;

            var layout = new DashLayout(pointA, pointB, stepLength, CurrentOffset(stepLength));
            if (layout.Count != _lines[handle.LineIndex].Segment.Length)
                Resize(handle, layout.Count, parentId, colorA, colorB, ref levelState);

            // Everything below is one struct write regardless of the dash count - MarchingDashesJob
            // turns it into per-dash transforms in LateTick.
            ref var line = ref _lines.ElementAt(handle.LineIndex);
            line.ParentId = parentId;
            line.PointA = pointA;
            line.PointB = pointB;
            line.Thickness = thickness;
            line.StepLength = stepLength;
            line.ColorA = colorA;
            line.ColorB = colorB;
        }

        // Grows/shrinks a line's dash count WITHOUT tearing down and rebuilding every dash: dash
        // index i means the same stretch of the line regardless of total count (DashLayout.GetSpan
        // only depends on i, stepLength and the offset, never on the total length), so the shared
        // [0, min(oldCount, newCount)) dashes are just moved into the new segment as-is - no
        // Ids/Instances Add or Remove for them, only their transform gets refreshed by the next job
        // run. Only the actual count DELTA is registered/unregistered with LevelState.
        private void Resize(MarchingLineChildrenHandle handle, int newCount, ObjectId parentId,
            float4 colorA, float4 colorB, ref LevelState levelState)
        {
            var line = _lines[handle.LineIndex];
            var oldSegment = line.Segment;
            var oldCount = oldSegment.Length;

            var newSegment = _dashes.Allocate(newCount); // allocate before freeing oldSegment, so they can't overlap
            var shared = math.min(oldCount, newCount);

            for (var i = 0; i < shared; i++)
                _dashes.Set(newSegment, i, _dashes.Get(oldSegment, i));

            if (newCount > oldCount)
            {
                for (var i = shared; i < newCount; i++)
                {
                    var objectId = _inframeObjectIdPool.Get();
                    _dashes.Set(newSegment, i, NewSlot(objectId, i));

                    var color = (i & 1) == 0 ? colorA : colorB;
                    _builder.AddInframeShape(objectId, parentId, true, ShapeId.Square.Fill, ShapeId.Null,
                        LineChildrenData.BuildTransform(float2.zero, float2.zero, 0f, line.Layer), color, ref levelState);
                }
            }
            else
            {
                for (var i = shared; i < oldCount; i++)
                {
                    var objectId = _dashes.Get(oldSegment, i).ObjectId;
                    _builder.RemoveInframeShape(objectId, ref levelState);
                    _inframeObjectIdPool.Return(objectId);
                }
            }

            for (var i = 0; i < oldCount; i++)
                _dashes.Set(oldSegment, i, default);
            _dashes.Free(oldSegment);

            _lines.ElementAt(handle.LineIndex).Segment = newSegment;
        }

        public void Destroy(ref MarchingLineChildrenHandle handle, ref LevelState levelState)
        {
            if (!handle.IsValid) return;

            var line = _lines[handle.LineIndex];
            if (line.IsAlive)
            {
                for (var i = 0; i < line.Segment.Length; i++)
                {
                    var objectId = _dashes.Get(line.Segment, i).ObjectId;
                    _builder.RemoveInframeShape(objectId, ref levelState);
                    _inframeObjectIdPool.Return(objectId);
                    _dashes.Set(line.Segment, i, default);
                }

                _dashes.Free(line.Segment);
                _layers.Release(line.Layer);
            }

            RemoveLine(handle.LineIndex);
            handle = default;
        }

        private static MarchingDashSlot NewSlot(ObjectId objectId, int dashIndex) => new()
        {
            ObjectId = objectId,
            DashIndex = dashIndex,
            // Left unresolved on purpose: adding the dash's object to LevelState is itself the
            // structural change that moves the maps' DataVersion, so the next LateTick re-resolves
            // the whole table anyway and anything filled in here would be thrown away.
            PositionIndex = MarchingDashSlot.UnresolvedIndex,
            RotationIndex = MarchingDashSlot.UnresolvedIndex,
            SizeIndex = MarchingDashSlot.UnresolvedIndex,
            ColorIndex = MarchingDashSlot.UnresolvedIndex,
        };

        private int AddLine(MarchingLine line)
        {
            if (_freeLines.Length > 0)
            {
                var reused = _freeLines[_freeLines.Length - 1];
                _freeLines.RemoveAt(_freeLines.Length - 1);
                _lines[reused] = line;
                return reused;
            }

            _lines.Add(line);
            return _lines.Length - 1;
        }
        private void RemoveLine(int lineIndex)
        {
            _lines[lineIndex] = new MarchingLine { Segment = SegmentHandle.Invalid };
            _freeLines.Add(lineIndex);
        }

        private float TotalPhase() => _playData.timeInframe * _settings.World.MarchingLineSpeed;
        private int CurrentPhaseStep() => (int)math.floor(TotalPhase());

        // Fractional position (world units, [0, stepLength)) within the current dash cell -
        // continuously sliding this is what makes the pattern crawl smoothly instead of popping
        // between discrete dash colors/positions every 1/MarchingLineSpeed seconds.
        private float CurrentOffset(float stepLength)
        {
            var totalPhase = TotalPhase();
            return (totalPhase - math.floor(totalPhase)) * math.max(stepLength, 0.0001f);
        }
    }
}
