using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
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
        // Pins TargetScope/TargetCounter to the active scope (level.Game, or the template in Prefab Mode) for
        // the operation's WHOLE life, replays included (LevelEditorOperation.TargetScope). False = locked
        // out or refused, and the operation is already released: read nothing off it afterwards.
        public static bool Execute(this LevelEditor editor, LevelEditorOperation operation, GameData gameData)
        {
            PinScope(operation, gameData);
            return editor.Execute(operation, gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }

        // Recursive: an OpGroup's children read `TargetScope ?? level.Game` themselves, and an unpinned child
        // in Prefab Mode edits an unrelated object sharing the scope-relative ObjectId. The group's scope is
        // pinned too, so a template resyncs ONCE per group. Pinned before the first Redo, never on replay.
        private static void PinScope(LevelEditorOperation operation, GameData gameData)
        {
            var scope = gameData.ActiveObjectScope;
            var counter = gameData.ActivePrefabId == null
                ? gameData.Level.Settings
                : (IObjectIdCounter)gameData.ActiveObjectScope;

            PinScope(operation, scope, counter);
        }

        private static void PinScope(LevelEditorOperation operation, IObjectScope scope, IObjectIdCounter counter)
        {
            operation.TargetScope = scope;
            operation.TargetCounter = counter;
            // Pooled operation types serve call sites with and without a selection snapshot, so these fields
            // are only sometimes set: clear first, or a stale value from an earlier rental leaks into a later
            // Undo/Redo. The "AndSelect" overloads set them again after this returns.
            operation.SelectionSnapshotBefore = null;
            operation.SelectionSnapshotAfter = null;

            if (operation is not ICompositeOperation composite) return;
            var children = composite.Children;
            for (var i = 0; i < children.Count; i++)
                PinScope(children[i], scope, counter);
        }

        /// <summary>
        /// Starts a batch that applies as one undo step. <paramref name="nameKey"/> is what the
        /// editor log/undo history shows; null takes the first child's own key.
        /// </summary>
        public static GroupBuilder BeginGroup(this LevelEditor editor, OperationPool pool, GameData gameData,
            string nameKey = null)
        {
            return new GroupBuilder(editor, pool, gameData, nameKey);
        }

        // init returns false to SKIP a target (the operation goes back unused). At N targets the single-
        // target "if (value == X) return;" guard must live inside the loop, or "make them all 8" is
        // suppressed when the first already was 8. Zero survivors executes nothing.
        public static bool ExecuteForEach<TOperation, TTarget>(this LevelEditor editor, OperationPool pool,
            GameData gameData, IReadOnlyList<TTarget> targets, Func<TOperation, TTarget, bool> init,
            string nameKey = null) where TOperation : LevelEditorOperation
        {
            using var builder = editor.BeginGroup(pool, gameData, nameKey);
            for (var i = 0; i < targets.Count; i++)
            {
                var operation = builder.Add<TOperation>();
                if (!init(operation, targets[i]))
                    builder.Discard(operation);
            }

            return builder.Commit();
        }

        public static bool ExecuteForEach<TOperation, TTarget>(this LevelEditor editor, OperationPool pool,
            GameData gameData, IReadOnlyList<TTarget> targets, Action<TOperation, TTarget> init,
            string nameKey = null) where TOperation : LevelEditorOperation
        {
            return editor.ExecuteForEach<TOperation, TTarget>(pool, gameData, targets,
                (operation, target) =>
                {
                    init(operation, target);
                    return true;
                }, nameKey);
        }

        public static LevelEditorOperation Redo(this LevelEditor editor, GameData gameData)
        {
            return editor.Redo(gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }

        public static LevelEditorOperation Undo(this LevelEditor editor, GameData gameData)
        {
            return editor.Undo(gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }

        /// <summary> The <see cref="GameData"/>-shaped form of <see cref="LevelEditor.TryStepJump"/>,
        /// so the history jump reads like every other edit in this folder. </summary>
        public static bool TryStepJump(this LevelEditor editor, OperationNode target, GameData gameData,
            bool notify = true)
        {
            return editor.TryStepJump(target, gameData.Level, gameData.MetaInfo.Meta,
                ref gameData.LevelState, notify);
        }

        // Selection as a side effect of THIS operation, folded into its undo step (SelectionSnapshotBefore/
        // After). Only for a genuine consequence; a manual click elsewhere uses SelectionService.Select.
        public static bool ExecuteAndSelect(this LevelEditor editor, LevelEditorOperation operation, GameData gameData,
            SelectionService selection, ObjectId newSelection)
        {
            var before = SnapshotObjectSelection(selection);
            // Clears both snapshot fields first - see its own comment. False: released, select nothing.
            if (!editor.Execute(operation, gameData)) return false;
            operation.SelectionSnapshotBefore = before;
            selection.DeselectAll();
            selection.Select(newSelection);
            operation.SelectionSnapshotAfter = new[] { newSelection };
            return true;
        }

        // The N-object form (a paste). What to select is a CALLBACK, not a list: a paste mints its ids inside
        // its first Redo, so nothing can name them until Execute has returned.
        public static bool ExecuteAndSelect(this LevelEditor editor, LevelEditorOperation operation, GameData gameData,
            SelectionService selection, Func<IReadOnlyList<ObjectId>> resolveNewSelection)
        {
            var before = SnapshotObjectSelection(selection);
            if (!editor.Execute(operation, gameData)) return false;

            var newSelection = resolveNewSelection();
            if (newSelection == null || newSelection.Count == 0) return true;

            operation.SelectionSnapshotBefore = before;
            selection.DeselectAll();

            var after = new ObjectId[newSelection.Count];
            for (var i = 0; i < newSelection.Count; i++)
            {
                selection.Select(newSelection[i]);
                after[i] = newSelection[i];
            }

            operation.SelectionSnapshotAfter = after;
            return true;
        }

        public static bool ExecuteAndSelectKey(this LevelEditor editor, LevelEditorOperation operation,
            GameData gameData,
            KeySelectionService keySelection, KeyId newSelection)
        {
            var before = SnapshotKeySelection(keySelection);
            if (!editor.Execute(operation, gameData)) return false;
            operation.SelectionSnapshotBefore = before;
            keySelection.DeselectAll();
            keySelection.Select(newSelection);
            operation.SelectionSnapshotAfter = new[] { newSelection };
            return true;
        }

        // For a MOVE that can be a no-op (KeyframeOperation.MoveSkipped). A lone skipped move is refused and
        // released, so Execute is false before wasSkipped is asked; wasSkipped covers a composite whose own
        // children skip. A skip leaves selection and both snapshots untouched.
        public static bool ExecuteAndReselectKeyUnlessSkipped(this LevelEditor editor, LevelEditorOperation operation,
            GameData gameData,
            KeySelectionService keySelection, KeyId oldSelection, KeyId newSelection, Func<bool> wasSkipped)
        {
            var before = SnapshotKeySelection(keySelection);
            if (!editor.Execute(operation, gameData)) return false;
            if (wasSkipped()) return true; // no selection change happened - leave both fields null

            operation.SelectionSnapshotBefore = before;
            keySelection.Deselect(oldSelection);
            keySelection.Select(newSelection);
            operation.SelectionSnapshotAfter = new[] { newSelection };
            return true;
        }

        // The batch form. Only the ONE executed operation carries the snapshots (UndoWithSelection reads only
        // the top-level one). applySelectionChange runs after Commit, when MoveSkipped is knowable; an all-
        // skipped batch is refused, so Commit is false and selection and both snapshots stay untouched.
        public static bool CommitAndReselectKeys(this GroupBuilder builder, KeySelectionService keySelection,
            Action applySelectionChange)
        {
            var before = SnapshotKeySelection(keySelection);
            if (!builder.Commit() || builder.Committed == null) return false;

            applySelectionChange();

            // Written unconditionally: an all-skipped batch has two identical snapshots, applying either is a
            // no-op, and comparing them would compare HashSet enumerations of undefined order.
            builder.Committed.SelectionSnapshotBefore = before;
            builder.Committed.SelectionSnapshotAfter = SnapshotKeySelection(keySelection);
            return true;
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

        /// <summary> Restores the selection an operation left behind - what a history jump applies
        /// once, at the node it lands on, instead of per replayed step. </summary>
        public static void ApplySelectionAfter(LevelEditorOperation operation, SelectionService selection,
            KeySelectionService keySelection)
        {
            ApplySelectionSnapshot(operation?.SelectionSnapshotAfter, selection, keySelection);
        }

        private static void ApplySelectionSnapshot(object snapshot, SelectionService selection,
            KeySelectionService keySelection)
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