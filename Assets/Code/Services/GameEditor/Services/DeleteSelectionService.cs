using System;
using System.Linq;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Services;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UniRx;
using Unity.Collections;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Wires KeybindingsService.DeleteAction to whatever is currently selected. Keyframes take
    /// priority over the object that owns them (deleting a selected keyframe is the more specific,
    /// narrower edit) - only when nothing keyframe-shaped is selected does Delete fall back to the
    /// selected object(s)/Prefab-Mode-highlighted object.
    ///
    /// Extension point for future domains: each domain gets its own TryDeleteXxx() returning
    /// whether it consumed the press. TryDeleteSelectedKeyframes() covers all three KeyId domains
    /// (object/audio/event, the last via LevelKeyOperationTypes - see EventsTimelineView) and takes
    /// priority, returning early since it's mutually exclusive with object selection
    /// (SelectionService/KeySelectionService enforce that - see KeySelectionService's own doc
    /// comment) - this also already covers a Prefab-Mode-selected keyframe correctly, since it
    /// resolves via GameData.ActiveObjectScope, scope-agnostic by design. TryDeletePrefabHighlightedObject()
    /// covers the one remaining Prefab-Mode case (a whole template object, not a keyframe) -
    /// SelectionService is a no-op while Prefab Mode is active (see SelectionService.Select's own
    /// comment), so TryDeleteSelectedObjects() can never see a template object either way.
    /// TryDeleteSelectedObjects() and TryDeleteSelectedAudioTracks() are NOT mutually exclusive with
    /// each other (SelectionService and AudioSelectionService are independent selection sets on
    /// different tabs), so both always run rather than short-circuiting on the first hit.
    /// </summary>
    public class DeleteSelectionService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly KeySelectionService _keySelection;
        private readonly SelectionService _objectSelection;
        private readonly AudioSelectionService _audioSelection;
        private readonly GameData _gameData;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly UIDocument _document;
        private readonly PrefabModeService _prefabModeService;
        private readonly PrefabTimelineView _prefabTimeline;

        private readonly CompositeDisposable _disposables = new(1);

        public DeleteSelectionService(KeybindingsService keybindings, KeySelectionService keySelection,
            SelectionService objectSelection, AudioSelectionService audioSelection, GameData gameData,
            LevelEditor editor, OperationPool operationPool, UIDocument document,
            PrefabModeService prefabModeService, PrefabTimelineView prefabTimeline)
        {
            _keybindings = keybindings;
            _keySelection = keySelection;
            _objectSelection = objectSelection;
            _audioSelection = audioSelection;
            _gameData = gameData;
            _editor = editor;
            _operationPool = operationPool;
            _document = document;
            _prefabModeService = prefabModeService;
            _prefabTimeline = prefabTimeline;
        }
        public void Initialize()
        {
            _keybindings.SubscribeDelete(OnDeletePerformed).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        private void OnDeletePerformed(InputAction.CallbackContext ctx)
        {
            if (_gameData.Level == null) return;
            // Delete is a raw InputSystem action, not routed through UI Toolkit focus - without
            // this guard, deleting a character while renaming an object/editing a frame field also
            // deletes the selected object/keyframe underneath the field.
            if (UIFocusUtils.IsEditingText(_document.rootVisualElement)) return;

            if (TryDeleteSelectedKeyframes()) return;
            if (TryDeletePrefabHighlightedObject()) return;

            var deletedObjects = TryDeleteSelectedObjects();
            var deletedAudioTracks = TryDeleteSelectedAudioTracks();
            _ = deletedObjects || deletedAudioTracks;
        }

        // Prefab Mode's own object binding (PrefabTimelineView.HighlightedObjectId), never routed
        // through SelectionService (see that type's own header comment) - SelectionService.SelectedCount
        // is always 0 while Prefab Mode is active, so TryDeleteSelectedObjects can never reach this.
        private bool TryDeletePrefabHighlightedObject()
        {
            if (!_prefabModeService.IsActive) return false;
            if (_prefabTimeline.HighlightedObjectId is not { } objectId) return false;

            _prefabTimeline.ClearHighlight();

            var operation = _operationPool.Get<OpLevelDeleteObject>();
            operation.Init(objectId);
            _editor.Execute(operation, _gameData);
            return true;
        }

        private bool TryDeleteSelectedKeyframes()
        {
            if (_keySelection.SelectedCount == 0) return false;

            var keys = _keySelection.SelectedKeys.ToArray(); // snapshot - Execute below can trigger re-entrant selection changes

            foreach (var key in keys)
            {
                if (key.IsEventKey)
                {
                    var levelOperation = (ILevelKeyframeOperation)_operationPool.Get(LevelKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                    levelOperation.InitRemove(key.Frame);
                    _editor.Execute((LevelEditorOperation)levelOperation, _gameData);
                    continue;
                }

                if (key.IsAudioKey)
                {
                    var audioOperation = (IAudioKeyframeOperation)_operationPool.Get(AudioKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                    audioOperation.InitRemove(key.AsAudioId, key.Frame);
                    _editor.Execute((LevelEditorOperation)audioOperation, _gameData);
                    continue;
                }

                if (!_gameData.ActiveObjectScope.Objects.TryGetValue(key.AsObjectId, out var obj)) continue;

                var operation = (IKeyframeOperation)_operationPool.Get(KeyOperationTypes.GetStructural((KeyTrack)key.Track, obj));
                operation.InitRemove(key.AsObjectId, key.Frame);
                _editor.Execute((LevelEditorOperation)operation, _gameData);
            }
            _keySelection.DeselectAll();
            return true;
        }

        private bool TryDeleteSelectedObjects()
        {
            if (_objectSelection.SelectedCount == 0) return false;

            // Deselect BEFORE executing the deletes, not after: LevelEditor.Execute fires
            // AnyApplied synchronously per operation, which SelectionService.ReaffirmSelection
            // listens to and re-emits OnAdd for every id still in SelectedIds - if deselection
            // happened last, the first delete in this loop would re-affirm a selection that
            // includes objects Execute just removed from LevelState, and e.g. InspectorView.OnAdd
            // would index LevelState.Instances.ObjectTypes[objectId] for an id that no longer exists.
            using var objectIds = _objectSelection.SelectedIds.ToNativeArray(Allocator.Temp);
            _objectSelection.DeselectAll();

            foreach (var objectId in objectIds)
            {
                var operation = _operationPool.Get<OpLevelDeleteObject>();
                operation.Init(objectId);
                _editor.Execute(operation, _gameData);
            }
            return true;
        }

        private bool TryDeleteSelectedAudioTracks()
        {
            if (_audioSelection.SelectedCount == 0) return false;

            // Same deselect-before-execute ordering as TryDeleteSelectedObjects, and same reason -
            // AudioSelectionService has no ReaffirmSelection of its own yet, but snapshotting
            // before mutating the live selection set while iterating is the safe default regardless.
            var audioIds = _audioSelection.SelectedIds.ToArray();
            _audioSelection.DeselectAll();

            foreach (var audioId in audioIds)
            {
                var operation = _operationPool.Get<OpLevelDeleteAudioTrack>();
                operation.Init(audioId);
                _editor.Execute(operation, _gameData);
            }
            return true;
        }
    }
}
