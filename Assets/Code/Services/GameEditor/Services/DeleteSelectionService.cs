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
    /// Wires KeybindingsService.DeleteAction to whatever is currently selected. WHICH domains one
    /// press reaches is <see cref="EditorInputRoles.ResolveDeleteTargets"/>'s answer (read it for why
    /// keyframes outrank the object owning them); this service is what carries that answer out.
    ///
    /// Extension point for future domains: each domain gets its own TryDeleteXxx() returning
    /// whether it consumed the press. TryDeleteSelectedKeyframes() covers all three KeyId domains
    /// (object/audio/event, the last via LevelKeyOperationTypes - see EventsTimelineView) and takes
    /// priority, returning early since it's mutually exclusive with object selection
    /// (SelectionService/KeySelectionService enforce that - see KeySelectionService's own doc
    /// comment) - this also already covers a Prefab-Mode-selected keyframe correctly, since it
    /// resolves via GameData.ActiveObjectScope, scope-agnostic by design. THERE IS NO PREFAB-MODE
    /// BRANCH: the selection is scope-relative, so TryDeleteSelectedObjects() deletes a template's
    /// objects through the same path it deletes the level's (operations redirect at
    /// LevelEditorOperation.TargetScope). It used to be a second source of "what is pointed at".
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

            // ONE SOUND FOR THE WHOLE PRESS, ahead of the branches rather than inside each of
            // them: Delete reaches several domains at once by design, and a removal that happened
            // to clear both objects and audio tracks is still one act the author performed.
            // Announced on intent rather than on success, because every TryDeleteXxx re-checks its
            // own selection and a press that resolved to a target is what the author is asking
            // about - the failure case is already audible through UserLogger.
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

            // One Delete press is one undo step, whichever mix of object/audio/event tracks the
            // selection spans - the child types are heterogeneous, which is exactly what a builder
            // is for over ExecuteForEach. No name key: every track has its own OpKeyXxx, so the
            // first child's is the only honest label.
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

            // Deselect BEFORE executing the deletes, not after: LevelEditor.Execute fires
            // AnyApplied synchronously per operation, which SelectionService.ReaffirmSelection
            // listens to and replays (OnReaffirm) for every id still in SelectedIds - if deselection
            // happened last, the first delete in this loop would re-affirm a selection that
            // includes objects Execute just removed from LevelState, and e.g. InspectorView.OnAdd
            // would index LevelState.Instances.ObjectTypes[objectId] for an id that no longer exists.
            // THE TEMPLATE'S ROOT IS FILTERED OUT RATHER THAN REFUSING THE PRESS: it is selectable
            // like any other row but it is not content - a template without a root materializes onto
            // nothing (see Prefab.Root) - so a selection of the root plus three objects deletes the
            // three. Outside Prefab Mode no id can be PrefabRoot, so the filter costs nothing there.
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

        // A DELETE TAKES THE SUBTREE, and it is not a convenience - leaving a child behind writes an
        // object whose parent no longer exists. The runtime will not draw it, the hierarchy has no
        // row to put it under, and the only thing that still knows it is there is the rules analyzer,
        // reporting an object the author cannot find. ObjectSubtreeUtils owns which ids that comes
        // to (a placement's materialized children are not among them - destroying the placement is
        // what removes those).
        //
        // Grouped, so it is ONE undo press - and so the restore runs in reverse (OpGroup.Undo),
        // which is why the targets go in deepest-last and come out of the group deepest-first: a
        // parent is put back before the child that looks for it.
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
