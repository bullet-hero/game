using System.Collections.Generic;
using BH.Core;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using UniRx;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Services
{
    // Renders a plain rect border around each selected object's own bounds.
    public class InframeSelectionService : BaseInframeService
    {
        private readonly Dictionary<ObjectId, List<MarchingLineChildrenHandle>> _lines;

        private readonly HashSet<ObjectId> _framePresentIds;
        private readonly List<ObjectId> _toRemoveBuffer;
        private readonly List<(float2 pointA, float2 pointB)> _endpointBuffer;

        private readonly CompositeDisposable _disposables;

        private readonly SelectionService _selection;
        private readonly MarchingLinesPool _pool;
        private readonly EditorSettings _settings;

        public InframeSelectionService(SelectionService selection, MarchingLinesPool pool,
            EditorSettings settings, GameData gameData, LevelPlayer player) : base(gameData, player)
        {
            _selection = selection;
            _pool = pool;
            _settings = settings;

            _lines = new Dictionary<ObjectId, List<MarchingLineChildrenHandle>>();
            _framePresentIds = new HashSet<ObjectId>();
            _toRemoveBuffer = new List<ObjectId>();
            _endpointBuffer = new List<(float2, float2)>();
            _disposables = new CompositeDisposable();
        }

        protected override void Create(ref LevelState levelState)
        {
            // OnAdd stays a no-op here (see Reconcile): building a border needs the newly
            // selected object's current frame data (LevelFrameState), which isn't necessarily
            // valid/consistent to read from an arbitrary OnAdd callsite, so creation is deferred
            // to the next Tick()'s Reconcile pass.
            //
            // OnRemove is handled immediately instead, because destroying an EXISTING border never
            // needs frame data, and waiting for our own next Tick() here specifically breaks
            // Delete: DeleteSelectionService deselects and deletes the object synchronously from
            // an input callback that runs before PlayerService.Tick() simulates this frame. If we
            // only noticed the deselection on our own next Tick(), this frame's LevelFrameState
            // would already have been built from a LevelState that still had the border's line
            // objects in it (destroyed too late to be excluded), leaving the border rendered for
            // one extra frame after the object itself is already gone.
            _selection.OnAdd.Subscribe(_ => { }).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnDeselected).AddTo(_disposables);
        }

        private void OnDeselected(ObjectId objectId)
        {
            if (!_lines.TryGetValue(objectId, out var lines)) return;
            DestroyLines(lines, ref GameData.LevelState);
            _lines.Remove(objectId);
        }

        protected override void Destroy(ref LevelState levelState)
        {
            foreach (var lines in _lines.Values)
                DestroyLines(lines, ref levelState);
            _lines.Clear();
            _disposables.Clear();
        }
        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            Reconcile(ref levelState, ref levelFrameState);

            foreach (var pair in _lines)
                UpdateLines(pair.Key, pair.Value, ref levelState, ref levelFrameState);
        }

        private void Reconcile(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            _framePresentIds.Clear();
            var frameIds = levelFrameState.FrameIds;
            for (var i = 0; i < frameIds.InstanceCount; i++)
                _framePresentIds.Add(frameIds.Ids[i]);

            // drop overlays for objects that got deselected OR fell out of the current frame -
            // _lines stays keyed by the RAW selected id (matching _selection's own OnAdd/OnRemove
            // events), translated to its LevelState-space id (see GameData.TryResolveFrameId) only
            // for the frame-presence check itself.
            _toRemoveBuffer.Clear();
            foreach (var objectId in _lines.Keys)
            {
                if (!_selection.IsSelected(objectId)
                    || !GameData.TryResolveFrameId(objectId, out var frameId)
                    || !_framePresentIds.Contains(frameId))
                    _toRemoveBuffer.Add(objectId);
            }
            foreach (var objectId in _toRemoveBuffer)
            {
                DestroyLines(_lines[objectId], ref levelState);
                _lines.Remove(objectId);
            }

            // create overlays for selected objects that ARE present this frame and don't have one yet
            using var enumerator = _selection.SelectedIds.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var objectId = enumerator.Current;
                if (_lines.ContainsKey(objectId)) continue;
                if (!GameData.TryResolveFrameId(objectId, out var frameId)) continue;
                if (!_framePresentIds.Contains(frameId)) continue;

                var lines = new List<MarchingLineChildrenHandle>();
                CreateLines(frameId, lines, ref levelState, ref levelFrameState);
                _lines.Add(objectId, lines);
            }
        }

        private void CreateLines(ObjectId frameId, List<MarchingLineChildrenHandle> lines,
            ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var thickness = _settings.InframeSelectionLineThickness;
            var step = _settings.InframeSelectionLineStepLength;

            _endpointBuffer.Clear();
            CollectEndpoints(frameId, thickness, ref levelFrameState, _endpointBuffer);

            var colorA = _settings.MarchingLineColorA;
            var colorB = _settings.MarchingLineColorB;

            foreach (var (pointA, pointB) in _endpointBuffer)
            {
                var handle = _pool.Create(frameId, pointA, pointB, thickness, step, colorA, colorB, ref levelState);
                lines.Add(handle);
            }
        }

        // Recomputes the current shape every tick (object size may animate while selected).
        // CollectEndpoints always returns exactly 4 endpoints, so this diff only ever triggers
        // right after a fresh Create (lines.Count == 0) - otherwise just push new endpoints into
        // the existing lines. objectId here is the RAW selected/_lines key - translated to its
        // LevelState-space id before any LevelState/LevelFrameState-touching call (see
        // GameData.TryResolveFrameId) - Reconcile already guarantees a translation exists for every
        // id still present in _lines at this point.
        private void UpdateLines(ObjectId objectId, List<MarchingLineChildrenHandle> lines,
            ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            if (!GameData.TryResolveFrameId(objectId, out var frameId)) return;

            var thickness = _settings.InframeSelectionLineThickness;
            var step = _settings.InframeSelectionLineStepLength;

            _endpointBuffer.Clear();
            CollectEndpoints(frameId, thickness, ref levelFrameState, _endpointBuffer);

            var colorA = _settings.MarchingLineColorA;
            var colorB = _settings.MarchingLineColorB;

            if (_endpointBuffer.Count != lines.Count)
            {
                DestroyLines(lines, ref levelState);
                lines.Clear();
                foreach (var (pointA, pointB) in _endpointBuffer)
                {
                    var handle = _pool.Create(frameId, pointA, pointB, thickness, step, colorA, colorB, ref levelState);
                    lines.Add(handle);
                }
                return;
            }

            for (var i = 0; i < lines.Count; i++)
            {
                var (pointA, pointB) = _endpointBuffer[i];
                var handle = lines[i];
                _pool.UpdateTransform(ref handle, frameId, pointA, pointB, thickness, step, colorA, colorB, ref levelState);
                lines[i] = handle;
            }
        }

        private void DestroyLines(List<MarchingLineChildrenHandle> lines, ref LevelState levelState)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                var handle = lines[i];
                _pool.Destroy(ref handle, ref levelState);
            }
            lines.Clear();
        }

        // Reads the object's already frame-resolved Size straight out of LevelFrameState instead
        // of the raw keyframe list - a `slice[0]` read would only ever reflect the FIRST keyframe's
        // value (as BuildInstancesJob's FrameMath.GetGlobalFloat2 evaluate does per-frame/time), so
        // the border would stay frozen whenever an object has more than one Size keyframe or the
        // edited keyframe isn't index 0. GlobalTransforms (not Local) is used so the border also
        // tracks correctly for an object whose OWN Size is anchor-stretched by ITS parent - Apply()
        // will use this exact same GlobalTransforms.size value as `parent.size` when composing our
        // line children onto this object later this same tick.
        private static void CollectEndpoints(ObjectId objectId, float thickness, ref LevelFrameState levelFrameState,
            List<(float2, float2)> buffer)
        {
            // Reconcile() only calls this for ids already confirmed present in the current frame.
            var frameIndex = levelFrameState.FrameIds.Id2Index[objectId];
            var size = levelFrameState.FrameInstances.GlobalTransforms[frameIndex].size;

            var half = size * 0.5f;
            // `outer` pushes each edge's own endpoints a full `thickness` past the object's actual
            // corner (along the edge's own direction), so the 4 separate strips overlap at the
            // corners instead of leaving square notches. `mid` offsets each edge's centerline
            // (perpendicular to its own direction) by half a thickness, so the whole border sits
            // OUTSIDE the object's bounds instead of straddling it and covering its content.
            var outer = half + thickness;
            var mid = half + thickness * 0.5f;

            buffer.Add((new float2(-outer.x, -mid.y), new float2(outer.x, -mid.y))); // bottom
            buffer.Add((new float2(mid.x, -outer.y), new float2(mid.x, outer.y))); // right
            buffer.Add((new float2(outer.x, mid.y), new float2(-outer.x, mid.y))); // top
            buffer.Add((new float2(-mid.x, outer.y), new float2(-mid.x, -outer.y))); // left
        }
    }
}
