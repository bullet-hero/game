using System;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;
using Unity.Collections;

namespace BH.Services.GameEditor.Utils
{
    public static class EditorExtensions
    {
        // Pins TargetScope/TargetCounter to whichever scope is currently active (level.Game by
        // default, or a Prefab's own template while Prefab Mode is open - see GameData.
        // ActiveObjectScope/PrefabModeService) for the WHOLE lifetime of this operation, including
        // every later Undo/Redo replay from the undo stack - see LevelEditorOperation.TargetScope's
        // own doc comment for why this must only ever happen here, on the FIRST Execute, not on
        // every Redo/Undo. LevelEditor itself resyncs every other placement of the same prefab
        // synchronously off the resulting TargetScope, before AnyApplied fires - see
        // LevelEditor.ResyncIfPrefabScoped. Prefab Mode never edits the specific placement it was
        // entered through any more (it doesn't even track which one - see PrefabModeService's own
        // doc comment), so every operation always follows ActiveObjectScope, full stop.
        public static void Execute(this LevelEditor editor, LevelEditorOperation operation, GameData gameData)
        {
            operation.TargetScope = gameData.ActiveObjectScope;
            operation.TargetCounter = gameData.ActivePrefabId == null
                ? gameData.Level.Settings
                : (IObjectIdCounter)gameData.ActiveObjectScope;
            // Pooled operation TYPES are shared across call sites that DO opt into a selection
            // snapshot (ExecuteAndSelect/ExecuteAndSelectKey/ExecuteAndReselectKeyUnlessSkipped
            // below) and ones that never touch selection at all (e.g. InspectorKeyValueTrackView's
            // plain value-edit Execute, using the SAME OpKeyXxxValue pool as LocalTimelineView's
            // move/add) - unlike TargetScope/TargetCounter (always set here, every call), these
            // fields are only sometimes populated, so a stale value from an EARLIER rental of this
            // same pooled instance could otherwise leak into an unrelated later Undo/Redo. Always
            // clear here first; the "AndSelect" overloads below set them again AFTER this returns.
            operation.SelectionSnapshotBefore = null;
            operation.SelectionSnapshotAfter = null;

            editor.Execute(operation, gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }
        public static LevelEditorOperation Redo(this LevelEditor editor, GameData gameData)
        {
            return editor.Redo(gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }
        public static LevelEditorOperation Undo(this LevelEditor editor, GameData gameData)
        {
            return editor.Undo(gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }

        // Selection as a side effect of THIS operation (e.g. auto-selecting a newly created object)
        // folded into its own undo step - see LevelEditorOperation.SelectionSnapshotBefore/After's
        // own doc comment. Only for selection that's a genuine consequence of the operation itself;
        // a plain manual click elsewhere (3D scene/timeline/hierarchy/Modifications list) must keep
        // using SelectionService.Select directly, never this.
        public static void ExecuteAndSelect(this LevelEditor editor, LevelEditorOperation operation, GameData gameData,
            SelectionService selection, ObjectId newSelection)
        {
            var before = SnapshotObjectSelection(selection);
            editor.Execute(operation, gameData); // clears both snapshot fields first - see its own comment
            operation.SelectionSnapshotBefore = before;
            selection.DeselectAll();
            selection.Select(newSelection);
            operation.SelectionSnapshotAfter = new[] { newSelection };
        }
        public static void ExecuteAndSelectKey(this LevelEditor editor, LevelEditorOperation operation, GameData gameData,
            KeySelectionService keySelection, KeyId newSelection)
        {
            var before = SnapshotKeySelection(keySelection);
            editor.Execute(operation, gameData); // clears both snapshot fields first - see its own comment
            operation.SelectionSnapshotBefore = before;
            keySelection.DeselectAll();
            keySelection.Select(newSelection);
            operation.SelectionSnapshotAfter = new[] { newSelection };
        }

        // Same idea as ExecuteAndSelectKey, but for a MOVE that can be a no-op (KeyframeOperation's
        // "target frame already occupied" skip - see its own MoveSkipped doc comment) - wasSkipped
        // is only meaningful to check AFTER Execute runs, so it's a callback capturing whichever
        // concrete IKeyframeOperation/IAudioKeyframeOperation the caller already cast `operation`
        // to, evaluated here right after Execute. Selection is left untouched entirely when skipped
        // (matches the pre-existing "if (MoveSkipped) continue" behavior, just also skipping the
        // snapshot-after write so this operation's undo step doesn't fold in a selection change that
        // never actually happened).
        public static void ExecuteAndReselectKeyUnlessSkipped(this LevelEditor editor, LevelEditorOperation operation, GameData gameData,
            KeySelectionService keySelection, KeyId oldSelection, KeyId newSelection, Func<bool> wasSkipped)
        {
            var before = SnapshotKeySelection(keySelection);
            editor.Execute(operation, gameData); // clears both snapshot fields first - see its own comment
            if (wasSkipped()) return; // no selection change happened - leave both fields null (no-op to apply)

            operation.SelectionSnapshotBefore = before;
            keySelection.Deselect(oldSelection);
            keySelection.Select(newSelection);
            operation.SelectionSnapshotAfter = new[] { newSelection };
        }

        public static LevelEditorOperation RedoWithSelection(this LevelEditor editor, GameData gameData,
            SelectionService selection, KeySelectionService keySelection)
        {
            var operation = editor.Redo(gameData);
            ApplySelectionSnapshot(operation?.SelectionSnapshotAfter, selection, keySelection);
            return operation;
        }
        public static LevelEditorOperation UndoWithSelection(this LevelEditor editor, GameData gameData,
            SelectionService selection, KeySelectionService keySelection)
        {
            var operation = editor.Undo(gameData);
            ApplySelectionSnapshot(operation?.SelectionSnapshotBefore, selection, keySelection);
            return operation;
        }

        private static ObjectId[] SnapshotObjectSelection(SelectionService selection)
        {
            using var ids = selection.SelectedIds.ToNativeArray(Allocator.Temp);
            return ids.ToArray();
        }
        private static KeyId[] SnapshotKeySelection(KeySelectionService keySelection)
        {
            var snapshot = new KeyId[keySelection.SelectedCount];
            var i = 0;
            foreach (var key in keySelection.SelectedKeys) snapshot[i++] = key;
            return snapshot;
        }
        private static void ApplySelectionSnapshot(object snapshot, SelectionService selection, KeySelectionService keySelection)
        {
            switch (snapshot)
            {
                case ObjectId[] ids:
                    selection.DeselectAll();
                    foreach (var id in ids) selection.Select(id);
                    break;
                case KeyId[] keys:
                    keySelection.DeselectAll();
                    foreach (var key in keys) keySelection.Select(key);
                    break;
            }
        }
    }
}
