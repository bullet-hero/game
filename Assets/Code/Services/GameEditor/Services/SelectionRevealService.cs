using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // "Select it here, see it there": picking an object in the hierarchy scrolls the timelines to
    // its clip, and picking a clip scrolls the hierarchy to its row. Both directions are one channel
    // rather than two wirings, because they are the same rule - and because a channel every surface
    // both feeds and listens to cannot develop a preferred direction.
    //
    // Nothing here moves a tab or a panel. Revealing is a scroll, never a navigation: a surface the
    // author is not looking at is scrolled where it stands, so switching to it later shows the
    // object already in view - and a surface they ARE looking at never jumps out from under them
    // because it was the one that made the selection.
    //
    // WHY NOT SelectionService.OnAdd DIRECTLY: that channel is the VISUAL one and deliberately
    // re-fires for the whole selection on every ReaffirmSelection, i.e. after every operation. A
    // reveal driven off it would drag every surface back onto the selection each time the author
    // edited anything - including the one they had just scrolled somewhere else on purpose. This
    // service is what turns those repeats back into "a selection that is genuinely NEW", by
    // remembering what it has already announced and forgetting it on deselect.

    /// <summary>
    /// Fires once per object that genuinely ENTERS the selection, for the surfaces that bring it
    /// into view (<see cref="Timelines.LevelTimelineView"/>, the frame hierarchy).
    /// </summary>
    public class SelectionRevealService : IInitializable, IDisposable
    {
        private readonly SelectionService _selection;

        private readonly HashSet<ObjectId> _announced = new();
        private readonly Subject<ObjectId> _revealed = new();
        private readonly CompositeDisposable _disposables = new(2);

        /// <summary> An object that just became selected - bring it into view where it is drawn. </summary>
        public IObservable<ObjectId> Revealed => _revealed;

        public SelectionRevealService(SelectionService selection) => _selection = selection;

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

        // The one way past the "genuinely new" filter above, and it exists because a PING is not a
        // selection: the author is asking for an object they have already selected to be shown again,
        // which is exactly the repeat this service exists to swallow. It stays a push into the same
        // channel rather than a second one, so the timelines and the hierarchy keep ONE subscription
        // and cannot end up scrolling for a selection but not for a ping.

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
            if (!_announced.Add(objectId)) return; // a reaffirm of something already selected
            _revealed.OnNext(objectId);
        }
        private void OnRemove(ObjectId objectId) => _announced.Remove(objectId);
    }
}
