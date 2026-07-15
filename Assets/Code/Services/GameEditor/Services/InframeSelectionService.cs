using System.Collections.Generic;
using BH.Core;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared;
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
            // NOTE: lines are intentionally NOT created here (see Reconcile) - Create(ref
            // LevelState) doesn't receive LevelFrameState, so there is no way yet to know which
            // selected objects actually exist in the current frame. These subscriptions just keep
            // the service reacting to selection changes between ticks; Reconcile() re-evaluates
            // the FULL selection every tick regardless.
            _selection.OnAdd.Subscribe(_ => { }).AddTo(_disposables);
            _selection.OnRemove.Subscribe(_ => { }).AddTo(_disposables);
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
                UpdateLines(pair.Key, pair.Value, ref levelState);
        }

        private void Reconcile(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            _framePresentIds.Clear();
            var frameIds = levelFrameState.FrameIds;
            for (var i = 0; i < frameIds.InstanceCount; i++)
                _framePresentIds.Add(frameIds.Ids[i]);

            // drop overlays for objects that got deselected OR fell out of the current frame
            _toRemoveBuffer.Clear();
            foreach (var objectId in _lines.Keys)
            {
                if (!_selection.IsSelected(objectId) || !_framePresentIds.Contains(objectId))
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
                if (!_framePresentIds.Contains(objectId)) continue;

                var lines = new List<MarchingLineChildrenHandle>();
                CreateLines(objectId, lines, ref levelState);
                _lines.Add(objectId, lines);
            }
        }

        private void CreateLines(ObjectId objectId, List<MarchingLineChildrenHandle> lines, ref LevelState levelState)
        {
            var thickness = _settings.InframeSelectionLineThickness;
            var step = _settings.InframeSelectionLineStepLength;

            _endpointBuffer.Clear();
            CollectEndpoints(objectId, thickness, ref levelState, _endpointBuffer);

            var colorA = _settings.MarchingLineColorA;
            var colorB = _settings.MarchingLineColorB;

            foreach (var (pointA, pointB) in _endpointBuffer)
            {
                var handle = _pool.Create(objectId, pointA, pointB, thickness, step, colorA, colorB, ref levelState);
                lines.Add(handle);
            }
        }

        // Recomputes the current shape every tick (object size may animate while selected). The
        // rect border is always 4 edges, so the endpoint count only differs from the existing
        // lines if the object's Size became unavailable (CollectEndpoints returns none) - handled
        // as a full rebuild; otherwise just push new endpoints into the existing lines.
        private void UpdateLines(ObjectId objectId, List<MarchingLineChildrenHandle> lines, ref LevelState levelState)
        {
            var thickness = _settings.InframeSelectionLineThickness;
            var step = _settings.InframeSelectionLineStepLength;

            _endpointBuffer.Clear();
            CollectEndpoints(objectId, thickness, ref levelState, _endpointBuffer);

            var colorA = _settings.MarchingLineColorA;
            var colorB = _settings.MarchingLineColorB;

            if (_endpointBuffer.Count != lines.Count)
            {
                DestroyLines(lines, ref levelState);
                lines.Clear();
                foreach (var (pointA, pointB) in _endpointBuffer)
                {
                    var handle = _pool.Create(objectId, pointA, pointB, thickness, step, colorA, colorB, ref levelState);
                    lines.Add(handle);
                }
                return;
            }

            for (var i = 0; i < lines.Count; i++)
            {
                var (pointA, pointB) = _endpointBuffer[i];
                var handle = lines[i];
                _pool.UpdateTransform(ref handle, objectId, pointA, pointB, thickness, step, colorA, colorB, ref levelState);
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

        private static void CollectEndpoints(ObjectId objectId, float thickness, ref LevelState levelState,
            List<(float2, float2)> buffer)
        {
            if (!levelState.Instances.Sizes.TryGetSlice(objectId, out var sizeSlice)) return;

            // An object with zero Size keyframes is valid data (see BH.Shared.defaults) - fall
            // back the same way FrameMath.GetGlobalFloat2 does, instead of treating it as "no size".
            var size = sizeSlice.Length == 0 ? defaults.size : sizeSlice[0].GetValue();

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
