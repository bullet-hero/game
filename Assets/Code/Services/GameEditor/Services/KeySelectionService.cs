using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Shared.Logging;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Selection for individual keyframes ("keys"), analogous to SelectionService but scoped
    /// much narrower: today it only mediates between LocalTimelineView and (in the future) a
    /// local inspector for the selected key's value; it is NOT a general-purpose selection
    /// system and SelectionService itself is untouched.
    ///
    /// A KeyId is either object-domain (KeyId.ObjectId is valid - a keyframe on the currently
    /// selected object's track) or event-domain (KeyId.ObjectId == ObjectId.Null - a future
    /// events timeline). The two domains are mutually exclusive by design:
    ///  - deselecting the active object (SelectionService.OnRemove) deselects every key that
    ///    belonged to it;
    ///  - selecting an object (SelectionService.OnAdd) deselects every currently selected event
    ///    key, and selecting an event key deselects every currently selected object (both
    ///    directions of "you can't have an object and an event key selected at once").
    /// Single-click-replaces vs shift-click-toggles policy is intentionally NOT here - it lives
    /// in the caller (LocalTimelineView), same split of responsibility as SelectionService vs
    /// GlobalTimelineView.OnTimelineItemClicked.
    /// </summary>
    public class KeySelectionService : IInitializable, IDisposable
    {
        private readonly SelectionService _objectSelection;

        private readonly HashSet<KeyId> _selectedKeys = new();
        private readonly Subject<KeyId> _onAdd = new();
        private readonly Subject<KeyId> _onRemove = new();
        private readonly CompositeDisposable _disposables;

        public int SelectedCount => _selectedKeys.Count;
        /// <summary> Live view of the current selection - snapshot with ToArray() before executing
        /// operations that might trigger re-entrant selection changes while iterating. </summary>
        public IReadOnlyCollection<KeyId> SelectedKeys => _selectedKeys;

        public IObservable<KeyId> OnAdd => _onAdd;
        public IObservable<KeyId> OnRemove => _onRemove;

        public KeySelectionService(SelectionService objectSelection)
        {
            _objectSelection = objectSelection;
            _disposables = new CompositeDisposable(4);
        }
        public void Initialize()
        {
            _objectSelection.OnRemove.Subscribe(DeselectForObject).AddTo(_disposables);
            _objectSelection.OnAdd.Subscribe(_ => DeselectEventKeys()).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        public bool IsSelected(KeyId key) => _selectedKeys.Contains(key);

        public void ToggleSelect(KeyId key)
        {
            if (!IsSelected(key)) Select(key);
            else Deselect(key);
        }
        public void Select(KeyId key)
        {
            if (!_selectedKeys.Add(key)) return;
            if (key.IsEventKey) _objectSelection.DeselectAll(); // mutual exclusion: event key selected -> drop object selection
            _onAdd.OnNext(key);
            BHLogger.Log<KeySelectionService>($"Select {key}, count={SelectedCount}");
        }
        public void Deselect(KeyId key)
        {
            if (!_selectedKeys.Remove(key)) return;
            _onRemove.OnNext(key);
            BHLogger.Log<KeySelectionService>($"Deselect {key}, count={SelectedCount}");
        }
        public void DeselectAll()
        {
            if (_selectedKeys.Count == 0) return;

            var snapshot = ToArray(_selectedKeys);
            _selectedKeys.Clear();
            foreach (var key in snapshot)
                _onRemove.OnNext(key);

            BHLogger.Log<KeySelectionService>("Deselect all keys");
        }

        /// <summary> Deselects every currently selected key belonging to the given object. </summary>
        private void DeselectForObject(ObjectId objectId)
        {
            if (_selectedKeys.Count == 0) return;

            var snapshot = ToArray(_selectedKeys);
            foreach (var key in snapshot)
            {
                if (key.ObjectId != objectId) continue;
                _selectedKeys.Remove(key);
                _onRemove.OnNext(key);
            }
        }
        /// <summary> Deselects every currently selected event-domain key. </summary>
        private void DeselectEventKeys()
        {
            if (_selectedKeys.Count == 0) return;

            var snapshot = ToArray(_selectedKeys);
            foreach (var key in snapshot)
            {
                if (!key.IsEventKey) continue;
                _selectedKeys.Remove(key);
                _onRemove.OnNext(key);
            }
        }

        // Snapshot so DeselectAll/DeselectForObject/DeselectEventKeys can safely mutate
        // _selectedKeys (and re-emit OnRemove) while iterating a stable copy of it.
        private static KeyId[] ToArray(HashSet<KeyId> source)
        {
            var array = new KeyId[source.Count];
            source.CopyTo(array);
            return array;
        }
    }
}
