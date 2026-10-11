using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // "Select it here, see it there": ONE channel for both directions. Revealing is a scroll, never a
    // navigation. It is not SelectionService.OnAdd because a repeat add must not drag surfaces back: only a
    // genuinely NEW selection is announced (OnReaffirm is never heard). Docs/Editor/EDITOR_SERVICES.md

    /// <summary>
    /// Fires once per object that genuinely ENTERS the selection, for the surfaces that bring it
    /// into view (<see cref="Timelines.LevelTimelineView"/>, the frame hierarchy).
    /// </summary>
    public class SelectionRevealService : IInitializable, IDisposable
    {
        private readonly SelectionService _selection;
        private readonly GameData _gameData;

        private readonly HashSet<ObjectId> _announced = new();
        private readonly Subject<ObjectId> _revealed = new();
        private readonly CompositeDisposable _disposables = new(2);

        /// <summary> An object that just became selected - bring it into view where it is drawn. </summary>
        public IObservable<ObjectId> Revealed => _revealed;

        public SelectionRevealService(SelectionService selection, GameData gameData)
        {
            _selection = selection;
            _gameData = gameData;
        }

        public void Initialize()
        {
            _selection.OnAdd.Subscribe(OnAdd).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnRemove).AddTo(_disposables);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _revealed.Dispose();
        }

        // The one way past the "genuinely new" filter: a PING is not a selection. A push into the same
        // channel, so the timelines and the hierarchy keep ONE subscription.

        /// <summary> Announces an object again on demand, whether or not it was announced before -
        /// see <see cref="PingSelectionService"/>. </summary>
        public void Reveal(ObjectId objectId)
        {
            if (!objectId.IsNotNull()) return;

            _announced.Add(objectId);
            _revealed.OnNext(objectId);
        }

        private void OnAdd(ObjectId objectId)
        {
            // Both consumers are LEVEL surfaces and template ids are unique only within it: inside Prefab
            // Mode nothing is announced or remembered, so leaving the mode starts clean.
            if (_gameData.ActivePrefabId != null) return;
            if (!_announced.Add(objectId)) return; // a repeat of something already selected
            _revealed.OnNext(objectId);
        }

        private void OnRemove(ObjectId objectId) => _announced.Remove(objectId);
    }
}