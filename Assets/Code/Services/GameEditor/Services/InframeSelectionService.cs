using System.Collections.Generic;
using BH.Core;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Utils;
using BH.SDK;
using BH.SDK.Transforms;
using BH.Services.Shared;
using UniRx;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Services
{
    // The shape of the selected object at the weight of the screen: the camera zoom is multiplied in (as the
    // gizmos and grid do) and the object's own scale divided out per axis (the dashes are its CHILDREN). Its
    // size is NOT divided out.

    /// <summary> Renders a marching-ants rect border around each selected object's own bounds, at a
    /// constant on-screen weight. </summary>
    public class InframeSelectionService : BaseInframeService
    {
        private readonly EditorPreviewModeService _preview;
        private readonly GizmosModeService _gizmosMode;
        private readonly Dictionary<ObjectId, List<MarchingLineChildrenHandle>> _lines;

        private readonly List<ObjectId> _toRemoveBuffer;
        private readonly List<SelectionBorderMath.Strip> _endpointBuffer;

        // The last box each selected effect was seen at: a scrub reinitializes the graph, so the next frame
        // has no particles.
        private readonly Dictionary<ObjectId, SelectionBox> _effectBoxes;

        private readonly CompositeDisposable _disposables;

        private readonly SelectionService _selection;
        private readonly MarchingLinesPool _pool;
        private readonly EditorSettings _settings;
        private readonly CameraDragViewportSettings _cameraSettings;
        private readonly Camera _camera;

        public InframeSelectionService(SelectionService selection, MarchingLinesPool pool,
            EditorSettings settings, CameraDragViewportSettings cameraSettings, Camera camera,
            GameData gameData, LevelPlayer player, EditorPreviewModeService preview,
            GizmosModeService gizmosMode)
            : base(gameData, player)
        {
            _preview = preview;
            _gizmosMode = gizmosMode;
            _selection = selection;
            _pool = pool;
            _settings = settings;
            _cameraSettings = cameraSettings;
            _camera = camera;

            _lines = new Dictionary<ObjectId, List<MarchingLineChildrenHandle>>();
            _effectBoxes = new Dictionary<ObjectId, SelectionBox>();
            _toRemoveBuffer = new List<ObjectId>();
            _endpointBuffer = new List<SelectionBorderMath.Strip>();
            _disposables = new CompositeDisposable();
        }

        // Every overlay answers the preview key alike (EditorPreviewModeService). The border ALONE also
        // answers the gizmo mode: GizmosMode.Hidden is the rung below None, and the border is all None still
        // drew; both fold into this Hidden.
        protected override bool Hidden
            => _preview.OverlaysHidden || !_gizmosMode.ActiveMode.HasSelectionBorder();

        protected override void Create(ref LevelState levelState)
        {
            // OnAdd stays a no-op (see Reconcile): a border needs frame data that is not valid at an
            // arbitrary call site. OnRemove is immediate: Delete deselects and deletes before
            // PlayerService.Tick, so a later teardown draws a stale frame.
            _selection.OnAdd.Subscribe(_ => { }).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnDeselected).AddTo(_disposables);
        }

        private void OnDeselected(ObjectId objectId)
        {
            if (!_lines.TryGetValue(objectId, out var lines)) return;
            DestroyLines(lines, ref GameData.LevelState);
            _lines.Remove(objectId);
            _effectBoxes.Remove(objectId);
        }

        protected override void Destroy(ref LevelState levelState)
        {
            foreach (var lines in _lines.Values)
                DestroyLines(lines, ref levelState);
            _lines.Clear();
            _effectBoxes.Clear();
            _disposables.Clear();
        }

        /// <summary> Zoom factor every authored number is multiplied by, the same one every other
        /// viewport overlay uses - 1 at the default zoom, so EditorSettings' values stay readable
        /// as "what this looks like on screen". </summary>
        private float ComputeSizeMultiplier()
            => _camera.orthographicSize / _cameraSettings.DefaultSize;

        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var multiplier = ComputeSizeMultiplier();
            var thickness = _settings.World.InframeSelectionLineThickness * multiplier;
            var step = _settings.World.InframeSelectionLineStepLength * multiplier;

            Reconcile(thickness, step, ref levelState, ref levelFrameState);

            foreach (var pair in _lines)
                UpdateLines(pair.Key, pair.Value, thickness, step, ref levelState, ref levelFrameState);
        }

        // Presence is asked per candidate id (Id2Index) instead of copying every frame id into a managed
        // HashSet each tick: the overlay's own dashes are objects in the frame, so the set grew with what it
        // managed.
        private void Reconcile(float thickness, float step, ref LevelState levelState,
            ref LevelFrameState levelFrameState)
        {
            var frameIds = levelFrameState.FrameIds;

            // In Prefab Mode the selection is read as EMPTY, not skipped: template ids are unique only within
            // their scope and would outline the wrong level object. Empty lets the teardown run; an early
            // return freezes the screen.
            var selectionApplies = GameData.ActivePrefabId == null;

            // drop overlays for objects that got deselected OR fell out of the current frame -
            // objectId is always a real LEVEL-scope id here, so no translation is needed any more
            // (used to go through the since removed GameData.TryResolveFrameId).
            _toRemoveBuffer.Clear();
            foreach (var objectId in _lines.Keys)
            {
                if (!selectionApplies || !_selection.IsSelected(objectId)
                                      || !frameIds.Id2Index.ContainsKey(objectId))
                    _toRemoveBuffer.Add(objectId);
            }

            foreach (var objectId in _toRemoveBuffer)
            {
                DestroyLines(_lines[objectId], ref levelState);
                _lines.Remove(objectId);
                _effectBoxes.Remove(objectId);
            }

            if (!selectionApplies) return;

            // create overlays for selected objects that ARE present this frame and don't have one yet
            using var enumerator = _selection.SelectedIds.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var objectId = enumerator.Current;
                if (_lines.ContainsKey(objectId)) continue;
                if (!frameIds.Id2Index.ContainsKey(objectId)) continue;

                var lines = new List<MarchingLineChildrenHandle>();
                CreateLines(objectId, lines, thickness, step, ref levelState, ref levelFrameState);
                _lines.Add(objectId, lines);
            }
        }

        private void CreateLines(ObjectId frameId, List<MarchingLineChildrenHandle> lines,
            float thickness, float step, ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            _endpointBuffer.Clear();
            CollectEndpoints(frameId, thickness, step, ref levelFrameState, _endpointBuffer);

            var colorA = _settings.World.MarchingLineColorA;
            var colorB = _settings.World.MarchingLineColorB;

            // Swapping the two colours is the whole of Strip.Inverted: the pool alternates from ColorA, so
            // the swapped pair inverts it.
            foreach (var strip in _endpointBuffer)
            {
                var handle = _pool.Create(frameId, strip.PointA, strip.PointB,
                    strip.Thickness, strip.StepLength,
                    strip.Inverted ? colorB : colorA, strip.Inverted ? colorA : colorB,
                    ref levelState);
                lines.Add(handle);
            }
        }

        // Recomputed every tick (size may animate). CollectEndpoints always returns 4, so the diff triggers
        // only after Create.
        private void UpdateLines(ObjectId objectId, List<MarchingLineChildrenHandle> lines,
            float thickness, float step, ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            _endpointBuffer.Clear();
            CollectEndpoints(objectId, thickness, step, ref levelFrameState, _endpointBuffer);

            var colorA = _settings.World.MarchingLineColorA;
            var colorB = _settings.World.MarchingLineColorB;

            if (_endpointBuffer.Count != lines.Count)
            {
                DestroyLines(lines, ref levelState);
                lines.Clear();
                foreach (var strip in _endpointBuffer)
                {
                    var handle = _pool.Create(objectId, strip.PointA, strip.PointB,
                        strip.Thickness, strip.StepLength,
                        strip.Inverted ? colorB : colorA, strip.Inverted ? colorA : colorB,
                        ref levelState);
                    lines.Add(handle);
                }

                return;
            }

            for (var i = 0; i < lines.Count; i++)
            {
                var strip = _endpointBuffer[i];
                var handle = lines[i];
                _pool.UpdateTransform(ref handle, objectId, strip.PointA, strip.PointB,
                    strip.Thickness, strip.StepLength,
                    strip.Inverted ? colorB : colorA, strip.Inverted ? colorA : colorB,
                    ref levelState);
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

        // Reads the frame-resolved Size/Scale from LevelFrameState, not the first keyframe (slice[0]).
        // GlobalTransforms, so an anchor-stretched size and the WHOLE parent-chain scale are right: Apply
        // composes our line children with these values.
        private void CollectEndpoints(ObjectId objectId, float worldThickness, float worldStep,
            ref LevelFrameState levelFrameState, List<SelectionBorderMath.Strip> buffer)
        {
            // Reconcile() only calls this for ids already confirmed present in the current frame.
            var frameIndex = levelFrameState.FrameIds.Id2Index[objectId];
            var transform = levelFrameState.FrameInstances.GlobalTransforms[frameIndex];

            var box = BoxOf(objectId, transform, ref levelFrameState);
            SelectionBorderMath.CollectStrips(box.Size, transform.scale, worldThickness, worldStep,
                buffer, box.Center);
        }

        /// <summary> What the border is drawn around, in the object's own local units: its extent,
        /// and where that extent's centre sits relative to the object's own. </summary>
        private readonly struct SelectionBox
        {
            public readonly float2 Size;
            public readonly float2 Center;

            public SelectionBox(float2 size, float2 center)
            {
                Size = size;
                Center = center;
            }
        }

        // An effect is outlined by its PARTICLES (PickObjectsJob.EffectBounds, the picker's box): its rect is
        // zero. Size AND offset are taken (world space), unrotated and divided into the strips' frame. A
        // rotated effect is not expressible.
        private SelectionBox BoxOf(ObjectId objectId, RectTransform2D transform,
            ref LevelFrameState levelFrameState)
        {
            if (!Player.Effects.TryGetBounds(ref levelFrameState, objectId, out var bounds))
            {
                // No live particles to measure. For an effect that is a FRAME, not a state - a scrub
                // reinitializes the graph - so the last box it was seen at is a far better answer
                // than its own zero rect, which would blink the border out and back.
                return _effectBoxes.TryGetValue(objectId, out var last)
                    ? last
                    : new SelectionBox(transform.size, float2.zero);
            }

            var scale = math.max(math.abs(transform.scale), SelectionBorderMath.MinScale);
            var offset = (bounds.Min + bounds.Max) * 0.5f - transform.GetCenterPoint();

            var box = new SelectionBox(
                (bounds.Max - bounds.Min) / scale,
                Math2D.RotateVector(offset, -transform.rotation) / scale);

            _effectBoxes[objectId] = box;
            return box;
        }
    }
}