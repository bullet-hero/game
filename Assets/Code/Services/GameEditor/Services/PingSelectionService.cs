using System;
using System.Collections.Generic;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Services;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // "Ping" is one press meaning "show me this object", and showing it means all three surfaces at
    // once: the viewport frames it, the level timeline scrolls to its clip, the hierarchy scrolls to
    // its row. The last two are NOT wired here - they already listen to SelectionRevealService, so
    // this service pushes into that one channel rather than growing a second set of subscriptions
    // that could drift out of step with the first (see SelectionRevealService.Reveal).
    //
    // WHY THE CURSOR IS NOT DERIVED: with several objects selected, each press walks to the next one,
    // and the walk may only restart when the SELECTION itself changes - not when the frame changes,
    // not when an operation reaffirms the selection, and not when the set is re-enumerated. So it is
    // remembered, invalidated from SelectionService.OnChanged (the channel that fires on real
    // mutations only, never on a reaffirm - read its own doc), and rebuilt lazily on the next press.
    // Deriving "next" from the set itself is impossible anyway: a NativeHashSet has no order to be
    // next in, which is also why PingCycle sorts.

    /// <summary>
    /// The Ping action: frames the next selected object on the whole viewport and reveals it on the
    /// timeline and in the frame hierarchy. Cycles through the selection, one object per press.
    /// </summary>
    public class PingSelectionService : IInitializable, IDisposable
    {
        private readonly SelectionService _selection;
        private readonly SelectionRevealService _reveal;
        private readonly EditorInputCameraView _inputCamera;
        private readonly LevelPlayer _player;
        private readonly GameData _gameData;
        private readonly UserLogger _logger;

        private readonly PingCycle _cycle = new();
        private readonly List<ObjectId> _buffer = new(8);
        private readonly Func<ObjectId, bool> _isPingable;

        private bool _orderDirty = true;

        private readonly CompositeDisposable _disposables = new(1);

        /// <summary> Whether there is anything to ping at all - what the toolbar button's enabled
        /// state reads. It asks about the SELECTION, not about the current frame: an object outside
        /// its span is still selected and still the thing the author means, and a button that
        /// disabled itself as the playhead moved would read as the feature breaking. It is off
        /// inside Prefab Mode: a ping resolves its target through LevelFrameState.FrameIds.Id2Index,
        /// and a template's id is unique only within the template, so a coinciding number would fly
        /// the camera to an unrelated level object. </summary>
        public bool CanPing => _gameData.ValidLevel && _gameData.ActivePrefabId == null
                                                    && _selection.SelectedCount > 0;

        public PingSelectionService(SelectionService selection, SelectionRevealService reveal,
            EditorInputCameraView inputCamera, LevelPlayer player, GameData gameData, UserLogger logger)
        {
            _selection = selection;
            _reveal = reveal;
            _inputCamera = inputCamera;
            _player = player;
            _gameData = gameData;
            _logger = logger;

            _isPingable = IsInCurrentFrame; // cached, so the walk allocates no delegate per press
        }

        public void Initialize()
        {
            _selection.OnChanged.Subscribe(_ => _orderDirty = true).AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();

        /// <summary> Frames and reveals the next selected object. Returns false when nothing could be
        /// pinged - an empty selection, or one whose every object is outside the current frame. </summary>
        public bool Ping()
        {
            if (!CanPing)
            {
                _cycle.Clear();
                return false;
            }

            if (_orderDirty) RebuildOrder();

            if (!_cycle.TryNext(_isPingable, out var objectId))
            {
                // Not a warning: a selected object simply not living on this frame is ordinary
                // authored data, and the author's next move is to scrub, not to fix anything.
                _logger.InfoKey("editor_ping_not-on-frame");
                return false;
            }

            FocusObject(objectId);
            _reveal.Reveal(objectId);
            return true;
        }

        private void RebuildOrder()
        {
            _buffer.Clear();
            using (var enumerator = _selection.SelectedIds.GetEnumerator())
            {
                while (enumerator.MoveNext())
                    _buffer.Add(enumerator.Current);
            }

            _cycle.Rebuild(_buffer);
            _orderDirty = false;
        }

        private bool IsInCurrentFrame(ObjectId objectId)
            => _player.LevelFrameState.FrameIds.Id2Index.ContainsKey(objectId);

        // GlobalTransforms, not the authored keyframes: what the author is looking at is the composed
        // frame value, parents and anchor stretching included - the same source the selection border
        // and the gizmo handles read, for the same reason. The rect is taken as its CENTRE plus its
        // rotated bounds rather than as position/size, since position is the PIVOT point and a
        // rotated object no longer fits inside its own size (RectTransform2D.GetBoundsSize).
        private void FocusObject(ObjectId objectId)
        {
            var frameIndex = _player.LevelFrameState.FrameIds.Id2Index[objectId];
            var transform = _player.LevelFrameState.FrameInstances.GlobalTransforms[frameIndex];

            _inputCamera.FocusRect(transform.GetCenterPoint(), transform.GetBoundsSize());
        }
    }
}