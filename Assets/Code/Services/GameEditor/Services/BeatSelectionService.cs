using System;
using System.Collections.Generic;
using BH.Shared.Logging;
using UniRx;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Selection for beat segments on EventsTimelineView - AudioSelectionService's shape, keyed by a
    /// segment's own StartFrame (see GameEditor's BeatSegmentUtils for why that is an identity).
    /// A segment lives on the timeline only, so there is no world-click Process here, same as
    /// KeySelectionService and AudioSelectionService.
    ///
    /// Identity being a frame has one consequence every caller shares with the keyframe tracks: an
    /// edit that moves a segment changes what it is called, so whoever moved it re-selects it at its
    /// new start.
    /// </summary>
    public class BeatSelectionService : IDisposable
    {
        private readonly HashSet<int> _selected = new();
        private readonly Subject<int> _onAdd = new();
        private readonly Subject<int> _onRemove = new();
        private readonly Subject<Unit> _onChanged = new();

        public int SelectedCount => _selected.Count;
        public IReadOnlyCollection<int> SelectedStartFrames => _selected;

        /// <summary> Per-segment visual channel - what a timeline's own highlight follows. </summary>
        public IObservable<int> OnAdd => _onAdd;
        public IObservable<int> OnRemove => _onRemove;

        /// <summary> Fires once per real mutation of the set, never for a no-op - what a multi-bind
        /// inspector rebuilds off. </summary>
        public IObservable<Unit> OnChanged => _onChanged;

        public void Dispose()
        {
            _onAdd.Dispose();
            _onRemove.Dispose();
            _onChanged.Dispose();
        }

        public bool IsSelected(int startFrame) => _selected.Contains(startFrame);

        public void ToggleSelect(int startFrame)
        {
            if (!IsSelected(startFrame)) Select(startFrame);
            else Deselect(startFrame);
        }
        public void Select(int startFrame)
        {
            if (startFrame == FrameRules.NoFrame) return;
            if (!_selected.Add(startFrame)) return;

            _onAdd.OnNext(startFrame);
            _onChanged.OnNext(Unit.Default);
            BHLogger.Log<BeatSelectionService>($"Select beat at {startFrame}, count={SelectedCount}");
        }
        public void Deselect(int startFrame)
        {
            if (!_selected.Remove(startFrame)) return;

            _onRemove.OnNext(startFrame);
            _onChanged.OnNext(Unit.Default);
            BHLogger.Log<BeatSelectionService>($"Deselect beat at {startFrame}, count={SelectedCount}");
        }
        public void DeselectAll()
        {
            if (_selected.Count == 0) return;

            var snapshot = new int[_selected.Count];
            _selected.CopyTo(snapshot);
            _selected.Clear();

            foreach (var startFrame in snapshot) _onRemove.OnNext(startFrame);
            _onChanged.OnNext(Unit.Default);

            BHLogger.Log<BeatSelectionService>("Deselect all beat segments");
        }

        /// <summary> Re-selects a segment at its new start after an edit moved it, without the
        /// selection ever going empty in between (which every bound view would rebuild on). </summary>
        public void Rebind(int oldStartFrame, int newStartFrame)
        {
            if (oldStartFrame == newStartFrame || !_selected.Contains(oldStartFrame)) return;

            Select(newStartFrame);
            Deselect(oldStartFrame);
        }
    }
}
