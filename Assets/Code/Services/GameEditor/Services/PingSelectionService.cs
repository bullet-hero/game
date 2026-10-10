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
    // "Ping" frames the object in the viewport and reaches the timeline and hierarchy through
    // SelectionRevealService.Reveal (one channel). The walk cursor is REMEMBERED, not derived (a
    // NativeHashSet has no order; PingCycle sorts) and invalidated from SelectionService.OnChanged alone.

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

        /// <summary>
        /// Whether there is anything to ping: asks about the SELECTION, not the frame. Off in Prefab Mode: a
        /// template's id is unique only within it and would fly the camera to an unrelated level object.
        /// </summary>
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

        // GlobalTransforms, not authored keyframes (the composed value, as the border and gizmos read). The
        // rect is its CENTRE plus rotated bounds: position is the PIVOT and a rotated object no longer fits
        // its size (GetBoundsSize).
        private void FocusObject(ObjectId objectId)
        {
            var frameIndex = _player.LevelFrameState.FrameIds.Id2Index[objectId];
            var transform = _player.LevelFrameState.FrameInstances.GlobalTransforms[frameIndex];

            _inputCamera.FocusRect(transform.GetCenterPoint(), transform.GetBoundsSize());
        }
    }
}