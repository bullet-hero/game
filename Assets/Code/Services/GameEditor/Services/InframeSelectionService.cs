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
        private readonly GizmosModeService _gizmosMode;
        private readonly Dictionary<ObjectId, List<MarchingLineChildrenHandle>> _lines;

        private readonly List<ObjectId> _toRemoveBuffer;
        private readonly List<SelectionBorderMath.Strip> _endpointBuffer;

        // The last box each selected effect was seen at. A scrub REINITIALIZES a graph, so for the
        // frame after one there are no live particles to measure and no bounds to read - and without
        // this the border collapsed to nothing for that frame and snapped back on the next, which
        // reads as the overlay glitching rather than as the effect restarting. Held only while the
        // object is selected; dropped with its lines.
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

        // Every editor overlay answers the preview key the same way - see
        // EditorPreviewModeService for why it is a teardown rather than a draw flag.
        //
        // AND THE BORDER ALONE ANSWERS THE GIZMO MODE, which no other overlay does: GizmosMode.Hidden
        // is the rung below None, and the border is the only thing None still drew. Folded into the
        // same Hidden the preview key uses rather than added as a second flag - both mean the same
        // thing to this service (tear the lines down, put them back when it goes away), and a mode
        // changed while the preview key is held has to come back to the right answer either way.
        protected override bool Hidden
            => _preview.OverlaysHidden || !_gizmosMode.ActiveMode.HasSelectionBorder();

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

        // Presence is asked per candidate id (Id2Index is exactly "which ids are in this frame", the
        // same map CollectEndpoints resolves through) instead of first copying every frame id into a
        // managed HashSet. That scan was O(objects in frame) with a GC-allocating set every tick,
        // and the overlay's own dashes are themselves objects in the frame - so a large selection
        // made the set it had to rebuild grow with the very thing it was there to manage.
        private void Reconcile(float thickness, float step, ref LevelState levelState,
            ref LevelFrameState levelFrameState)
        {
            var frameIds = levelFrameState.FrameIds;

            // INSIDE PREFAB MODE THE SELECTION IS READ AS EMPTY rather than skipped over, and the
            // difference matters: SelectedIds then holds ids of the open TEMPLATE, which are unique
            // only within that scope (see ObjectId's own doc comment) and can numerically equal an
            // unrelated level object's id - an overlay drawn off one would outline the wrong object.
            // Reading it as empty lets the teardown loop below run normally, so nothing survives the
            // transition; an early return would have frozen whatever was on screen.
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

            // SWAPPING THE TWO COLOURS IS THE WHOLE OF Strip.Inverted, and it is expressed here
            // rather than as a phase field on the line because the pool already alternates from
            // ColorA - handing it the pair the other way round inverts the pattern exactly, with no
            // extra state to keep in step through MarchingLine and its job.
            foreach (var strip in _endpointBuffer)
            {
                var handle = _pool.Create(frameId, strip.PointA, strip.PointB,
                    strip.Thickness, strip.StepLength,
                    strip.Inverted ? colorB : colorA, strip.Inverted ? colorA : colorB,
                    ref levelState);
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

        // Reads the object's already frame-resolved Size/Scale straight out of LevelFrameState
        // instead of the raw keyframe lists - a `slice[0]` read would only ever reflect the FIRST
        // keyframe's value (as BuildInstancesJob's FrameMath.GetGlobalFloat2 evaluate does
        // per-frame/time), so the border would stay frozen whenever an object has more than one
        // Size keyframe or the edited keyframe isn't index 0. GlobalTransforms (not Local) is used
        // so the border also tracks correctly for an object whose OWN Size is anchor-stretched by
        // ITS parent, and so the scale divided back out is the WHOLE accumulated parent chain -
        // Apply() will use these exact same GlobalTransforms values as `parent.size`/`parent.scale`
        // when composing our line children onto this object later this same tick.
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

        // AN EFFECT IS OUTLINED BY ITS PARTICLES, NOT BY ITS RECT - the same answer the picker gives
        // (PickObjectsJob.EffectBounds), so what an author clicks and what they then see selected are
        // one box. An effect's rect is zero unless somebody authored a size onto it, and a zero rect
        // draws a border two line-widths across: technically visible, useless as an outline.
        //
        // BOTH HALVES OF THAT BOX HAVE TO BE TAKEN, not just its size. Particles are in WORLD space
        // and go wherever they were emitted, so the box is not centred on the object that emitted
        // them - taking the size alone drew a correctly-sized rectangle around the emitter while the
        // particles sat somewhere else entirely.
        //
        // Both are converted into the strips' own frame, which is the object's: they are its
        // CHILDREN, so RectTransform2D.Apply rotates whatever they carry by the parent's rotation and
        // multiplies it by the parent's scale on the way to the screen, and a child's local origin
        // lands on the parent's own centre. Hence: unrotate, then divide. The one thing this cannot
        // express is a rotated effect - a world AABB drawn inside a rotated parent is drawn rotated -
        // and that is accepted rather than fixed, since detaching the strips from the object is what
        // makes them follow it for free.
        //
        // A bare rect and a prefab placement keep their zero, deliberately: they are group nodes and
        // are selected from the hierarchy or a timeline, where the selection is already visible.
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