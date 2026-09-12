using System.Collections.Generic;
using BH.Core;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using UniRx;
using UnityEngine;

namespace BH.Services.GameEditor.Services
{
    // The border is the one overlay whose SHAPE is the selected object's and whose WEIGHT is not:
    // both of the object's own scalings are divided back out, so a dash is the same number of
    // pixels around a 0.1-unit bullet and around a full-screen background.
    //
    // - the CAMERA's zoom is multiplied in, exactly as GizmosOverlayService/GridOverlayService do
    //   it (EditorSettings' numbers are therefore read as "at CameraDragViewportSettings
    //   .DefaultSize"). Without it the border is a hairline the moment the author pulls back to
    //   look at a whole level - the case it is most needed in.
    // - the OBJECT's own scale is divided out, per axis. The dashes are children of the object
    //   (that is what makes them follow it for free), so RectTransform2D.Apply multiplies
    //   everything they carry by the parent's scale - a thickness authored in world units reached
    //   the screen already multiplied by it.
    //
    // What is NOT divided out is the object's size: the border has to describe the rect, so the
    // endpoints stay exactly its bounds.

    /// <summary> Renders a marching-ants rect border around each selected object's own bounds, at a
    /// constant on-screen weight. </summary>
    public class InframeSelectionService : BaseInframeService
    {
        private readonly EditorPreviewModeService _preview;
        private readonly Dictionary<ObjectId, List<MarchingLineChildrenHandle>> _lines;

        private readonly List<ObjectId> _toRemoveBuffer;
        private readonly List<SelectionBorderMath.Strip> _endpointBuffer;

        private readonly CompositeDisposable _disposables;

        private readonly SelectionService _selection;
        private readonly MarchingLinesPool _pool;
        private readonly EditorSettings _settings;
        private readonly CameraDragViewportSettings _cameraSettings;
        private readonly Camera _camera;

        public InframeSelectionService(SelectionService selection, MarchingLinesPool pool,
            EditorSettings settings, CameraDragViewportSettings cameraSettings, Camera camera,
            GameData gameData, LevelPlayer player, EditorPreviewModeService preview)
            : base(gameData, player)
        {
            _preview = preview;
            _selection = selection;
            _pool = pool;
            _settings = settings;
            _cameraSettings = cameraSettings;
            _camera = camera;

            _lines = new Dictionary<ObjectId, List<MarchingLineChildrenHandle>>();
            _toRemoveBuffer = new List<ObjectId>();
            _endpointBuffer = new List<SelectionBorderMath.Strip>();
            _disposables = new CompositeDisposable();
        }

        // Every editor overlay answers the preview key the same way - see
        // EditorPreviewModeService for why it is a teardown rather than a draw flag.
        protected override bool Hidden => _preview.IsActive;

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

        // Presence is asked per candidate id (Id2Index is exactly "which ids are in this frame", the
        // same map CollectEndpoints resolves through) instead of first copying every frame id into a
        // managed HashSet. That scan was O(objects in frame) with a GC-allocating set every tick,
        // and the overlay's own dashes are themselves objects in the frame - so a large selection
        // made the set it had to rebuild grow with the very thing it was there to manage.
        private void Reconcile(float thickness, float step, ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var frameIds = levelFrameState.FrameIds;

            // drop overlays for objects that got deselected OR fell out of the current frame -
            // objectId is always a real LEVEL-scope id now (SelectionService is a no-op while Prefab
            // Mode is active, see SelectionService.Select's own comment), so no translation is needed
            // any more (used to go through the since removed GameData.TryResolveFrameId).
            _toRemoveBuffer.Clear();
            foreach (var objectId in _lines.Keys)
            {
                if (!_selection.IsSelected(objectId) || !frameIds.Id2Index.ContainsKey(objectId))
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

            foreach (var strip in _endpointBuffer)
            {
                var handle = _pool.Create(frameId, strip.PointA, strip.PointB,
                    strip.Thickness, strip.StepLength, colorA, colorB, ref levelState);
                lines.Add(handle);
            }
        }

        // Recomputes the current shape every tick (object size may animate while selected).
        // CollectEndpoints always returns exactly 4 endpoints, so this diff only ever triggers
        // right after a fresh Create (lines.Count == 0) - otherwise just push new endpoints into
        // the existing lines. objectId is always a real LEVEL-scope id now (see Reconcile's own
        // comment) - no translation needed any more.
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
                        strip.Thickness, strip.StepLength, colorA, colorB, ref levelState);
                    lines.Add(handle);
                }
                return;
            }

            for (var i = 0; i < lines.Count; i++)
            {
                var strip = _endpointBuffer[i];
                var handle = lines[i];
                _pool.UpdateTransform(ref handle, objectId, strip.PointA, strip.PointB,
                    strip.Thickness, strip.StepLength, colorA, colorB, ref levelState);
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

        // Reads the object's already frame-resolved Size/Scale straight out of LevelFrameState
        // instead of the raw keyframe lists - a `slice[0]` read would only ever reflect the FIRST
        // keyframe's value (as BuildInstancesJob's FrameMath.GetGlobalFloat2 evaluate does
        // per-frame/time), so the border would stay frozen whenever an object has more than one
        // Size keyframe or the edited keyframe isn't index 0. GlobalTransforms (not Local) is used
        // so the border also tracks correctly for an object whose OWN Size is anchor-stretched by
        // ITS parent, and so the scale divided back out is the WHOLE accumulated parent chain -
        // Apply() will use these exact same GlobalTransforms values as `parent.size`/`parent.scale`
        // when composing our line children onto this object later this same tick.
        private static void CollectEndpoints(ObjectId objectId, float worldThickness, float worldStep,
            ref LevelFrameState levelFrameState, List<SelectionBorderMath.Strip> buffer)
        {
            // Reconcile() only calls this for ids already confirmed present in the current frame.
            var frameIndex = levelFrameState.FrameIds.Id2Index[objectId];
            var transform = levelFrameState.FrameInstances.GlobalTransforms[frameIndex];

            SelectionBorderMath.CollectStrips(transform.size, transform.scale, worldThickness, worldStep, buffer);
        }
    }
}
