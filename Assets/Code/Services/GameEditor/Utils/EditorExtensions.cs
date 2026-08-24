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
            PinScope(operation, gameData);
            editor.Execute(operation, gameData.Level, gameData.MetaInfo.Meta, ref gameData.LevelState);
        }

        // Recursive, because an OpGroup's children each read `TargetScope ?? level.Game` on
        // THEMSELVES - a child left unpinned silently falls back to level.Game, and since ObjectId
        // numbering is scope-relative that is not a harmless miss inside Prefab Mode: it edits an
        // unrelated object that happens to share the number. The group's own scope is pinned too,
        // and that is what lets LevelEditor.ResyncIfPrefabScoped resync a template ONCE for a whole
        // group instead of once per child.
        //
        // Doing it here rather than in OpGroup.Redo is the same rule the single-operation case has
        // always followed: pinned once, before the first Redo, never re-derived on a replay.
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

        // init returns false to SKIP that target - the rented operation is handed back unused and
        // nothing about it reaches the undo buffer. That is not a convenience: every single-target
        // call site guards itself with `if (value == Object.Xxx) return;`, and at N targets that
        // guard has to move inside the loop or a legitimate "make them all 8" is suppressed just
        // because the first target already was 8. Zero survivors means nothing executes at all.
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

        // The N-object form, for an operation that inserts a whole set at once (a paste). Selecting
        // what was just pasted is exactly the "genuine consequence of the operation itself" case the
        // single-object overload above documents, so it folds into the same undo step.
        //
        // What to select is a CALLBACK, not a list: a paste mints its ids inside its own first Redo,
        // so nothing can name them until Execute has returned. Taking a list would mean either
        // reading it before it is filled or running the operation before the helper it is passed to.
        public static void ExecuteAndSelect(this LevelEditor editor, LevelEditorOperation operation, GameData gameData,
            SelectionService selection, Func<IReadOnlyList<ObjectId>> resolveNewSelection)
        {
            var before = SnapshotObjectSelection(selection);
            editor.Execute(operation, gameData); // clears both snapshot fields first - see its own comment

            var newSelection = resolveNewSelection();
            if (newSelection == null || newSelection.Count == 0) return;

            operation.SelectionSnapshotBefore = before;
            selection.DeselectAll();

            var after = new ObjectId[newSelection.Count];
            for (var i = 0; i < newSelection.Count; i++)
            {
                selection.Select(newSelection[i]);
                after[i] = newSelection[i];
            }

            operation.SelectionSnapshotAfter = after;
        }

        public static void ExecuteAndSelectKey(this LevelEditor editor, LevelEditorOperation operation,
            GameData gameData,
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
        public static void ExecuteAndReselectKeyUnlessSkipped(this LevelEditor editor, LevelEditorOperation operation,
            GameData gameData,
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

        // The batch form of ExecuteAndReselectKeyUnlessSkipped. Only the ONE operation the builder
        // actually executed carries the snapshots - writing them onto the children of a group would
        // be pointless, since UndoWithSelection/RedoWithSelection only ever read the top-level
        // operation's. applySelectionChange runs after Commit because a move's own "target frame
        // already occupied" skip (KeyframeOperation.MoveSkipped) is only knowable by then; a batch
        // where every move skipped leaves the selection - and therefore both snapshots - untouched.
        public static bool CommitAndReselectKeys(this GroupBuilder builder, KeySelectionService keySelection,
            Action applySelectionChange)
        {
            var before = SnapshotKeySelection(keySelection);
            if (!builder.Commit()) return false;

            applySelectionChange();

            // Written unconditionally rather than only when something moved: a batch where every
            // move skipped ends up with two identical snapshots, and applying either of those is a
            // no-op. Comparing them to decide would mean comparing two HashSet enumerations, whose
            // order is not guaranteed - a false "changed" reading is the best case there.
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