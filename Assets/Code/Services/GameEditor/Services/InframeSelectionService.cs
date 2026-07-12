using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GamePlayer;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Utils;
using UniRx;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Services
{
    public class InframeSelectionService : BaseInframeService
    {
        private readonly Dictionary<int, RectChildrenData> _rectangles;

        // Scratch state, rebuilt every Update() — objectIds actually present in the frame
        // CURRENTLY being simulated. A selected object is not guaranteed to be one of them
        // (e.g. selected from Timeline for a frame range that isn't playing right now, or
        // simply left selected while the user scrubs elsewhere) — this is exactly the bug
        // being fixed here: the old code created/updated an inframe rect for every selected
        // id unconditionally, regardless of whether that object exists in this frame at all.
        private readonly HashSet<int> _framePresentIds;
        private readonly List<int> _toRemoveBuffer;

        private readonly CompositeDisposable _disposables;

        private readonly SelectionService _selection;
        private readonly LevelStateInframePool _inframePool;
        private readonly LevelStateBuilder _builder;
        private readonly EditorSettings _settings;

        public InframeSelectionService(SelectionService selection,
            LevelStateInframePool inframePool, LevelStateBuilder builder,
            EditorSettings settings, GameData gameData, LevelPlayer player) : base(gameData, player)
        {
            _selection = selection;
            _inframePool = inframePool;
            _builder = builder;
            _settings = settings;

            _rectangles = new Dictionary<int, RectChildrenData>();
            _framePresentIds = new HashSet<int>();
            _toRemoveBuffer = new List<int>();
            _disposables = new CompositeDisposable();
        }

        protected override void Create(ref LevelState levelState)
        {
            // NOTE: rectangles are intentionally NOT created here anymore (that was the bug).
            // Create(ref LevelState) doesn't receive LevelFrameState, so at this point there is
            // no way to know which selected objects actually exist in the current frame.
            // Reconciliation happens every Update() instead, where both states are available —
            // the subscriptions below just keep the service reacting to selection changes
            // between ticks; Reconcile() itself re-evaluates the FULL selection each time, so
            // these handlers don't need to do anything beyond existing (kept for symmetry/
            // readability and in case you want to hook something cheaper than a full Reconcile
            // per selection change later).
            _selection.OnAdd.Subscribe(_ => { }).AddTo(_disposables);
            _selection.OnRemove.Subscribe(_ => { }).AddTo(_disposables);
        }
        protected override void Destroy(ref LevelState levelState)
        {
            foreach (var rect in _rectangles.Values)
                Destroy(rect, ref levelState);
            _rectangles.Clear();
            _disposables.Clear();
        }
        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            Reconcile(ref levelState, ref levelFrameState);

            foreach (var pair in _rectangles)
                Update(pair.Key, pair.Value, ref levelState);
        }

        // Fix: drops overlays for anything deselected OR no longer present in the current
        // frame, and only creates overlays for selected objects that ARE present. Runs every
        // Update() (not just on selection change) because frame presence for an ALREADY
        // selected object can change on its own as the user scrubs/plays, without the
        // selection itself changing.
        //
        // ASSUMPTION: LevelFrameState.FrameIds exposes InstanceCount + an Ids array indexed
        // [0, InstanceCount) — mirrors exactly how FrameHierarchyView already reads it
        // (_player.LevelFrameState.FrameIds.InstanceCount / .Ids[i]). If a faster native
        // membership check already exists on FrameIds elsewhere in the codebase, prefer that
        // over rebuilding this HashSet every tick.
        private void Reconcile(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            _framePresentIds.Clear();
            var frameIds = levelFrameState.FrameIds;
            for (var i = 0; i < frameIds.InstanceCount; i++)
                _framePresentIds.Add(frameIds.Ids[i]);

            // drop overlays for objects that got deselected OR fell out of the current frame
            _toRemoveBuffer.Clear();
            foreach (var objectId in _rectangles.Keys)
            {
                if (!_selection.IsSelected(objectId) || !_framePresentIds.Contains(objectId))
                    _toRemoveBuffer.Add(objectId);
            }
            foreach (var objectId in _toRemoveBuffer)
            {
                Destroy(_rectangles[objectId], ref levelState);
                _rectangles.Remove(objectId);
            }

            // create overlays for selected objects that ARE present this frame and don't have one yet
            using var enumerator = _selection.SelectedIds.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var objectId = enumerator.Current;
                if (_rectangles.ContainsKey(objectId)) continue;
                if (!_framePresentIds.Contains(objectId)) continue;
                _rectangles.Add(objectId, Create(objectId, ref levelState));
            }
        }
        
        private void Update(int objectId, RectChildrenData rect, ref LevelState levelState)
        {
            // NOTE (pre-existing, not part of this fix): this indexer assumes objectId has an
            // entry in TextureInstances.ColorStates, i.e. that it's a texture object. A plain
            // RectObject selected+in-frame would throw here. Left as-is since it's outside the
            // frame-presence bug reported — worth hardening the same way (TryGet + a sensible
            // default) if non-texture objects can legitimately reach this point.
            var colorStateSlice = levelState.TextureInstances.ColorStates[objectId];

            var values = colorStateSlice.Length == 0
                ? defaults.color4x4.InverseRGB()
                : colorStateSlice[0].GetValues1().InverseRGB();

            // c0 = BL, c1 = BR, c2 = TL, c3 = TR
            var colorsUp = new float4x4(values.c2, values.c3, _settings.InframeSelectionColor, _settings.InframeSelectionColor);
            var colorsRight = new float4x4(values.c1, _settings.InframeSelectionColor, values.c3, _settings.InframeSelectionColor);
            var colorsDown = new float4x4(_settings.InframeSelectionColor, _settings.InframeSelectionColor, values.c0, values.c1);
            var colorsLeft = new float4x4(_settings.InframeSelectionColor, values.c0, _settings.InframeSelectionColor, values.c2);
            rect.UpdateColors(colorsUp, colorsRight, colorsDown, colorsLeft, ref levelState);
        }
        private RectChildrenData Create(int objectId, ref LevelState levelState)
        {
            var rect = new RectChildrenData(_inframePool);
            rect.Create(_settings.InframeSelectionThickness, _settings.InframeSelectionColor, objectId, _builder, ref levelState);
            return rect;
        }
        private void Destroy(RectChildrenData rect, ref LevelState levelState)
        {
            rect.Destroy(_builder, ref levelState);
            rect.Dispose(_inframePool);
        }
    }
}