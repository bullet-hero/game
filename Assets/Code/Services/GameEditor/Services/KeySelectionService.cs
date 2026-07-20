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
    /// much narrower: mediates between LocalTimelineView and InspectorKeyView (the selected key's
    /// value editor); it is NOT a general-purpose selection system and SelectionService/
    /// AudioSelectionService themselves are untouched.
    ///
    /// A KeyId is exactly one of: object-domain (KeyId.Type == Object - a keyframe on the
    /// currently selected RectObject's track), audio-domain (KeyId.Type == Audio - a keyframe on
    /// the currently selected LevelTrack's Volume/StereoPan), or event-domain (KeyId.Type == Event
    /// - one of EventsTimelineView's level-global tracks, see KeyId.Event). All three are mutually
    /// exclusive by design:
    ///  - deselecting the active object/audio track (SelectionService/AudioSelectionService's
    ///    OnRemove) deselects every key that belonged to it;
    ///  - selecting an object deselects every currently selected event key AND audio key;
    ///    selecting an audio track deselects every currently selected event key AND object key;
    ///    selecting an event key deselects every currently selected object AND audio track
    ///    selection outright (via SelectionService/AudioSelectionService.DeselectAll).
    /// Single-click-replaces vs shift-click-toggles policy is intentionally NOT here - it lives
    /// in the caller (LocalTimelineView), same split of responsibility as SelectionService vs
    /// GlobalTimelineView.OnTimelineItemClicked.
    /// </summary>
    public class KeySelectionService : IInitializable, IDisposable
    {
        private readonly SelectionService _objectSelection;
        private readonly AudioSelectionService _audioSelection;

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

        public KeySelectionService(SelectionService objectSelection, AudioSelectionService audioSelection)
        {
            _objectSelection = objectSelection;
            _audioSelection = audioSelection;
            _disposables = new CompositeDisposable(6);
        }
        public void Initialize()
        {
            _objectSelection.OnRemove.Subscribe(DeselectForObject).AddTo(_disposables);
            _objectSelection.OnAdd.Subscribe(_ =>
            {
                DeselectEventKeys();
                DeselectAudioKeys();
            }).AddTo(_disposables);

            _audioSelection.OnRemove.Subscribe(DeselectForAudio).AddTo(_disposables);
            _audioSelection.OnAdd.Subscribe(_ =>
            {
                DeselectEventKeys();
                DeselectObjectKeys();
            }).AddTo(_disposables);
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
            if (key.IsEventKey)
            {
                // mutual exclusion: event key selected -> drop both object and audio selection
                _objectSelection.DeselectAll();
                _audioSelection.DeselectAll();
            }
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
                // KeyId.Id is a raw int shared across owner domains (Object/Audio/Event) - IsObjectKey
                // must gate the comparison, or an audio/event key whose Id numerically matches
                // objectId.value would be misidentified as belonging to this object.
                if (!key.IsObjectKey || key.AsObjectId != objectId) continue;
                _selectedKeys.Remove(key);
                _onRemove.OnNext(key);
            }
        }
        /// <summary> Deselects every currently selected key belonging to the given audio track. </summary>
        private void DeselectForAudio(AudioId audioId)
        {
            if (_selectedKeys.Count == 0) return;

            var snapshot = ToArray(_selectedKeys);
            foreach (var key in snapshot)
            {
                if (!key.IsAudioKey || key.AsAudioId != audioId) continue;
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
        /// <summary> Deselects every currently selected audio-domain key. </summary>
        private void DeselectAudioKeys()
        {
            if (_selectedKeys.Count == 0) return;

            var snapshot = ToArray(_selectedKeys);
            foreach (var key in snapshot)
            {
                if (!key.IsAudioKey) continue;
                _selectedKeys.Remove(key);
                _onRemove.OnNext(key);
            }
        }
        /// <summary> Deselects every currently selected object-domain key. </summary>
        private void DeselectObjectKeys()
        {
            if (_selectedKeys.Count == 0) return;

            var snapshot = ToArray(_selectedKeys);
            foreach (var key in snapshot)
            {
                if (key.IsEventKey || key.IsAudioKey) continue;
                _selectedKeys.Remove(key);
                _onRemove.OnNext(key);
            }
        }

        // Snapshot so DeselectAll/DeselectForObject/DeselectForAudio/DeselectEventKeys/
        // DeselectAudioKeys/DeselectObjectKeys can safely mutate _selectedKeys (and re-emit
        // OnRemove) while iterating a stable copy of it.
        private static KeyId[] ToArray(HashSet<KeyId> source)
        {
            var array = new KeyId[source.Count];
            source.CopyTo(array);
            return array;
        }
    }
}
