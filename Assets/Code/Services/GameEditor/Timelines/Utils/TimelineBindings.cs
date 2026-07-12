using System;
using System.Collections.Generic;
using UniRx;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Universal binding timelineId -> domain object (objectId, reference, key — anything).
    /// The timeline internally operates only with its int-Ids; everything needed about the real object
    /// (text, color, icon) is obtained by the owner through this binder in its ITimelineItemsSource implementation.
    ///
    /// Each binding change increments Version and fires Changed — subscribe to it
    /// and call MarkDirty so that already visible elements reread their data.
    /// </summary>
    public sealed class TimelineBindings<TObject> : IDisposable
    {
        private readonly Dictionary<int, TObject> _map = new();
        private readonly Subject<Unit> _onChanged = new();

        public IObservable<Unit> OnChanged => _onChanged;

        public int Version { get; private set; }
        public int Count => _map.Count;

        public void Bind(int timelineId, TObject obj)
        {
            _map[timelineId] = obj;
            Bump();
        }

        public bool Unbind(int timelineId)
        {
            if (!_map.Remove(timelineId)) return false;
            Bump();
            return true;
        }

        public bool TryGet(int timelineId, out TObject obj) => _map.TryGetValue(timelineId, out obj);

        public bool Contains(int timelineId) => _map.ContainsKey(timelineId);

        public void Clear()
        {
            if (_map.Count == 0) return;
            _map.Clear();
            Bump();
        }

        private void Bump()
        {
            unchecked { Version++; }
            _onChanged.OnNext(Unit.Default);
        }

        public void Dispose()
        {
            _onChanged.Dispose();
            _map.Clear();
        }
    }
}