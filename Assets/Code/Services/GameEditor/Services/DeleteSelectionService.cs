using System;
using System.Linq;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Services;
using BH.Services.GameEditor.Models;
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
    /// selected object(s) themselves.
    ///
    /// Extension point for future domains: each domain gets its own TryDeleteXxx() returning
    /// whether it consumed the press. TryDeleteSelectedKeyframes() covers all three KeyId domains
    /// (object/audio/event, the last via LevelKeyOperationTypes - see EventsTimelineView) and takes
    /// priority, returning early since it's mutually exclusive with object selection
    /// (SelectionService/KeySelectionService enforce that - see KeySelectionService's own doc
    /// comment). TryDeleteSelectedObjects() and
    /// TryDeleteSelectedAudioTracks() are NOT mutually exclusive with each other (SelectionService
    /// and AudioSelectionService are independent selection sets on different tabs), so both always
    /// run rather than short-circuiting on the first hit.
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
        private readonly EditorPanelsService _panels;
        private readonly PrefabModeService _prefabModeService;

        private readonly CompositeDisposable _disposables = new(1);

        public DeleteSelectionService(KeybindingsService keybindings, KeySelectionService keySelection,
            SelectionService objectSelection, AudioSelectionService audioSelection, GameData gameData,
            LevelEditor editor, OperationPool operationPool, UIDocument document,
            EditorPanelsService panels, PrefabModeService prefabModeService)
        {
            _keybindings = keybindings;
            _keySelection = keySelection;
            _objectSelection = objectSelection;
            _audioSelection = audioSelection;
            _gameData = gameData;
            _editor = editor;
            _operationPool = operationPool;
            _document = document;
            _panels = panels;
            _prefabModeService = prefabModeService;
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

            var deletedObjects = TryDeleteSelectedObjects();
            var deletedAudioTracks = TryDeleteSelectedAudioTracks();
            _ = deletedObjects || deletedAudioTracks;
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
                var isActivePlacement = _gameData.ActivePlacement != null && objectId == _gameData.ActivePlacement.ObjectId;
                if (isActivePlacement)
                {
                    // Deleting root FROM its own Prefab Timeline (the tab whose whole local
                    // coordinate space it anchors) doesn't make sense - no-op instead, same as
                    // InspectorRectView disables its Delete button for this exact selection.
                    if (_panels.IsPrefabTimelineActive) continue;

                    // Deleting the SAME placement from anywhere else (GlobalTimelineView, canvas,
                    // Hierarchy, ...) is a normal, allowed delete - but leaving Prefab Mode pointed
                    // at an object that's about to stop existing would leave PrefabTimelineView/the
                    // Inspector's ActivePlacement binding dangling, so exit first.
                    _prefabModeService.ExitPrefabMode();
                }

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
