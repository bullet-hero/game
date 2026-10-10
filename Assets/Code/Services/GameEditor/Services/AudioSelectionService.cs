using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Selection of LevelTrack audio clips (by AudioId), fed only by AudioTimelineView clicks. The
    /// replace-vs-toggle click policy lives in the caller, as with SelectionService.
    /// </summary>
    public class AudioSelectionService : IDisposable
    {
        private readonly HashSet<AudioId> _selectedIds = new();
        private readonly Subject<AudioId> _onAdd = new();
        private readonly Subject<AudioId> _onRemove = new();
        private readonly Subject<Unit> _onChanged = new();

        public int SelectedCount => _selectedIds.Count;
        public IReadOnlyCollection<AudioId> SelectedIds => _selectedIds;

        public IObservable<AudioId> OnAdd => _onAdd;
        public IObservable<AudioId> OnRemove => _onRemove;

        /// <summary>
        /// Fires once per real mutation of the set (once for a whole DeselectAll, never for a no-op).
        /// </summary>
        public IObservable<Unit> OnChanged => _onChanged;

        public void Dispose()
        {
            _onAdd.Dispose();
            _onRemove.Dispose();
            _onChanged.Dispose();
        }

        public bool IsSelected(AudioId audioId) => _selectedIds.Contains(audioId);

        public void ToggleSelect(AudioId audioId)
        {
            if (!IsSelected(audioId)) Select(audioId);
            else Deselect(audioId);
        }
        public void Select(AudioId audioId)
        {
            if (!audioId.IsValid()) return;
            if (!_selectedIds.Add(audioId)) return;
            _onAdd.OnNext(audioId);
            _onChanged.OnNext(Unit.Default);
            BHLogger.Log<AudioSelectionService>($"Select {audioId}, count={SelectedCount}");
        }
        public void Deselect(AudioId audioId)
        {
            if (!_selectedIds.Remove(audioId)) return;
            _onRemove.OnNext(audioId);
            _onChanged.OnNext(Unit.Default);
            BHLogger.Log<AudioSelectionService>($"Deselect {audioId}, count={SelectedCount}");
        }
        public void DeselectAll()
        {
            if (_selectedIds.Count == 0) return;

            var snapshot = ToArray(_selectedIds);
            _selectedIds.Clear();
            foreach (var audioId in snapshot)
                _onRemove.OnNext(audioId);
            _onChanged.OnNext(Unit.Default);

            BHLogger.Log<AudioSelectionService>("Deselect all audio tracks");
        }

        // Snapshot so DeselectAll can safely emit OnRemove while iterating a stable copy,
        // same pattern as KeySelectionService.ToArray.
        private static AudioId[] ToArray(HashSet<AudioId> source)
        {
            var array = new AudioId[source.Count];
            source.CopyTo(array);
            return array;
        }
    }
}
