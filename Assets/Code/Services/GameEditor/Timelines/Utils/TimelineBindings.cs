using System;
using System.Collections.Generic;
using UniRx;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Binding timelineId -> domain object. The timeline works only with int ids; the owner
    /// resolves text/colour/icon through this in its ITimelineItemsSource. Each change bumps Version and
    /// fires Changed (call MarkDirty). </summary>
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