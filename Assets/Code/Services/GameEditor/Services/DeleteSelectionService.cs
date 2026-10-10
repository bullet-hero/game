using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Operations.Beat;
using BH.GameEditor.Services;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using UniRx;
using Unity.Collections;
using UnityEngine.InputSystem;
using VContainer.Unity;
using BH.Services.Shared.Audio;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Carries out the global Delete keybinding (EditorInputRoles.ResolveDeleteTargets picks the domains). No
    /// Prefab Mode branch: selection is scope-relative. Objects and audio tracks both always run.
    /// </summary>
    public class DeleteSelectionService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly KeySelectionService _keySelection;
        private readonly SelectionService _objectSelection;
        private readonly AudioSelectionService _audioSelection;
        private readonly BeatSelectionService _beatSelection;
        private readonly GameData _gameData;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly ScreenPanel _panel;
        private readonly AppAudioService _audio;

        private readonly CompositeDisposable _disposables = new(1);
        private readonly List<ObjectId> _deleteRoots = new();
        private readonly List<ObjectId> _deleteTargets = new();

        public DeleteSelectionService(KeybindingsService keybindings, KeySelectionService keySelection,
            SelectionService objectSelection, AudioSelectionService audioSelection,
            BeatSelectionService beatSelection, GameData gameData,
            LevelEditor editor, OperationPool operationPool, ScreenPanel panel,
            AppAudioService audio)
        {
            _keybindings = keybindings;
            _keySelection = keySelection;
            _objectSelection = objectSelection;
            _audioSelection = audioSelection;
            _beatSelection = beatSelection;
            _gameData = gameData;
            _editor = editor;
            _operationPool = operationPool;
            _panel = panel;
            _audio = audio;
        }
        public void Initialize()
        {
            _keybindings.On(ShortcutId.EditorDelete).Subscribe(_ => OnDeletePerformed()).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        private void OnDeletePerformed()
        {
            if (_gameData.Level == null) return;
            // Delete is polled against the keyboard, not routed through UI Toolkit focus - without
            // this guard, deleting a character while renaming an object/editing a frame field also
            // deletes the selected object/keyframe underneath the field.
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.Delete,
                    UIFocusUtils.IsEditingText(_panel.Root))) return;

            DeleteSelected();
        }

        // Split from the key handler so a surface that is NOT the keyboard can run the same delete -
        // the toolbar's registered command, and through it the palette. The focus guard stays with
        // the key press alone, since it is about typing into a field and nothing else is typing.

        /// <summary> Deletes whatever is selected, by the priority EditorInputRoles decides. </summary>
        public void DeleteSelected()
        {
            if (_gameData.Level == null) return;

            // The priority itself is EditorInputRoles' call; this service only carries it out. Each
            // TryDeleteXxx still re-checks its own selection - the flags answer WHICH domains a press
            // reaches, not whether the delete then succeeds.
            var targets = EditorInputRoles.ResolveDeleteTargets(
                hasKeyframes: _keySelection.SelectedCount > 0,
                hasObjects: _objectSelection.SelectedCount > 0,
                hasAudioTracks: _audioSelection.SelectedCount > 0,
                hasBeatSegments: _beatSelection.SelectedCount > 0);

            // ONE sound for the whole press, announced on intent: a failure is already audible through
            // UserLogger.
            if (targets != DeleteTargets.None) _audio.PlayUi(UiSound.Drop);

            if (targets.HasFlag(DeleteTargets.Keyframes)) { TryDeleteSelectedKeyframes(); return; }

            if (targets.HasFlag(DeleteTargets.Objects)) TryDeleteSelectedObjects();
            if (targets.HasFlag(DeleteTargets.AudioTracks)) TryDeleteSelectedAudioTracks();
            if (targets.HasFlag(DeleteTargets.BeatSegments)) TryDeleteSelectedBeatSegments();
        }

        private bool TryDeleteSelectedKeyframes()
        {
            if (_keySelection.SelectedCount == 0) return false;

            var keys = _keySelection.SelectedKeys.ToArray(); // snapshot - Execute below can trigger re-entrant selection changes

            // One Delete press is one undo step whatever mix of object/audio/event tracks is selected. No
            // name key: every track has its own OpKeyXxx, so the first child's is the only honest label.
            using var group = _editor.BeginGroup(_operationPool, _gameData);

            foreach (var key in keys)
            {
                if (key.IsEventKey)
                {
                    var levelOperation = (ILevelKeyframeOperation)group.Add(LevelKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                    levelOperation.InitRemove(key.Frame);
                    continue;
                }

                if (key.IsAudioKey)
                {
                    var audioOperation = (IAudioKeyframeOperation)group.Add(AudioKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                    audioOperation.InitRemove(key.AsAudioId, key.Frame);
                    continue;
                }

                if (!_gameData.ActiveObjectScope.Objects.TryGetValue(key.AsObjectId, out var obj)) continue;

                var operation = (IKeyframeOperation)group.Add(KeyOperationTypes.GetStructural((KeyTrack)key.Track, obj));
                operation.InitRemove(key.AsObjectId, key.Frame);
            }

            group.Commit();
            _keySelection.DeselectAll();
            return true;
        }

        private bool TryDeleteSelectedObjects()
        {
            if (_objectSelection.SelectedCount == 0) return false;

            // Deselect BEFORE executing: AnyApplied makes ReaffirmSelection replay ids Execute just removed
            // (a dead id in InspectorView.OnAdd). The template's root is filtered out, not refused:
            // selectable but not content.
            _deleteRoots.Clear();
            foreach (var objectId in _objectSelection.SelectedIds)
                if (objectId != ObjectId.PrefabRoot)
                    _deleteRoots.Add(objectId);

            // Deselect BEFORE executing the deletes, not after - see the comment above.
            _objectSelection.DeselectAll();
            if (_deleteRoots.Count == 0) return false;

            DeleteSubtrees(_deleteRoots);
            return true;
        }

        // A delete takes the SUBTREE: a left-behind child is an orphan (not drawn, no hierarchy row, found
        // only by the rules analyzer). Grouped = one undo; targets go in deepest-last so Undo restores a
        // parent before its child.
        private void DeleteSubtrees(IEnumerable<ObjectId> objectIds)
        {
            _deleteTargets.Clear();
            ObjectSubtreeUtils.CollectIds(_gameData.ActiveObjectScope, objectIds, _deleteTargets);
            if (_deleteTargets.Count == 0) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData, "op_level_delete_object");

            for (var i = _deleteTargets.Count - 1; i >= 0; i--)
                group.Add<OpLevelDeleteObject>().Init(_deleteTargets[i]);

            group.Commit();
        }

        // Same deselect-before-execute ordering as the two above. A segment is addressed by its start
        // frame, so a stale selection here would name a frame the next edit could hand to a different
        // segment entirely.
        private bool TryDeleteSelectedBeatSegments()
        {
            if (_beatSelection.SelectedCount == 0) return false;

            var startFrames = _beatSelection.SelectedStartFrames.ToArray();
            _beatSelection.DeselectAll();

            using var group = _editor.BeginGroup(_operationPool, _gameData, "op_level_beat_remove");

            foreach (var startFrame in startFrames)
                group.Add<OpLevelBeatRemove>().Init(startFrame);

            group.Commit();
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

            using var group = _editor.BeginGroup(_operationPool, _gameData);

            foreach (var audioId in audioIds)
                group.Add<OpLevelDeleteAudioTrack>().Init(audioId);

            group.Commit();
            return true;
        }
    }
}
