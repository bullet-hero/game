using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;
using UniRx;

namespace BH.GameEditor
{
    public class LevelEditor : IDisposable
    {
        private readonly OperationBuffer _operationBuffer;
        private readonly OperationPool _operationPool;

        // Reused across every resync pass rather than allocated per call - see
        // ResyncIfPrefabScoped, which clears it on entry.
        private readonly HashSet<PrefabId> _resyncedPrefabs = new();

        // See GetPlacementOwners. The epoch moves on every applied operation, before any Subject
        // fires, so a subscriber asking for the index already gets one describing the edited level.
        private readonly PlacementOwnerIndex _owners = new();
        private long _appliedCount;
        private long _ownersEpoch = -1;
        private IObjectScope _ownersScope;
        private int _ownersCount = -1;

        // THREE SUBJECTS, THREE QUESTIONS. UndoApplied and RedoApplied are the author stepping
        // through history (Ctrl+Z / Ctrl+Y, a history jump) and nothing else - a fresh Execute is
        // neither, and used to fire RedoApplied, which is why every edit played the undo/redo tick.
        // AnyApplied is "the level changed", whatever changed it; anything that must follow every
        // edit (PlayerService.ForceUpdate through EditorService) listens there.
        private readonly Subject<LevelEditorOperation> _undoApplied = new();
        private readonly Subject<LevelEditorOperation> _redoApplied = new();
        private readonly Subject<LevelEditorOperation> _anyApplied = new();

        public IObservable<LevelEditorOperation> UndoApplied => _undoApplied;
        public IObservable<LevelEditorOperation> RedoApplied => _redoApplied;
        public IObservable<LevelEditorOperation> AnyApplied => _anyApplied;

        // THE READ-ONLY GATE SITS HERE AND NOT ON THE BUTTONS, for the reason BusyGateService's own
        // header gives about the busy slot: a disabled button says nothing to a keybinding, to the
        // command palette, or to a gizmo drag committing on release. Everything that writes to a
        // level passes through the three methods below, so one flag covers all of it.
        //
        // Set by Services.GameEditor's EditorReadOnlyService, which is what a history jump holds
        // while it replays. TryStepJump is deliberately NOT gated - it is the thing holding the lock.

        /// <summary> While true every edit is refused. </summary>
        public bool IsLocked { get; set; }

        public LevelEditor(OperationBuffer operationBuffer, OperationPool operationPool)
        {
            _operationBuffer = operationBuffer;
            _operationPool = operationPool;
        }

        public void Dispose()
        {
            _undoApplied.Dispose();
            _redoApplied.Dispose();
            _anyApplied.Dispose();
        }

        // A REFUSED OPERATION IS RELEASED, NEVER JUST DROPPED. Every caller rents from OperationPool
        // before calling this (GroupBuilder.Commit included), so returning early without releasing
        // leaks that instance out of its pool permanently.
        public void Execute(LevelEditorOperation operation, Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (IsLocked)
            {
                _operationPool.Release(operation);
                return;
            }

            _operationBuffer.Add(operation);
            operation.Redo(level, meta, ref levelState);
            ResyncIfPrefabScoped(operation, level, ref levelState);
            _appliedCount++;

            // AFTER Redo and ONLY HERE - see LevelEditorOperation.Describe. The node is the one the
            // Add above just stepped onto, and an Undo/Redo of it later reuses what was written now
            // rather than asking again: the numbers an operation describes are the ones it applied,
            // and asking a second time after an Undo would read the state it just reverted.
            var node = _operationBuffer.Graph.Current;
            if (node != null) node.Details = SafeDescribe(operation, level);

            _operationBuffer.NotifyApplied();

            BHLogger.Log<LevelEditor>($"Execute {operation.OperationNameKey}");
            _anyApplied.OnNext(operation);
        }

        public LevelEditorOperation Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (IsLocked) return null;
            if (!_operationBuffer.TryRedo(out var operation)) return null;
            operation.Redo(level, meta, ref levelState);
            ResyncIfPrefabScoped(operation, level, ref levelState);
            _appliedCount++;
            _operationBuffer.NotifyApplied();
            _redoApplied.OnNext(operation);
            _anyApplied.OnNext(operation);
            return operation;
        }

        public LevelEditorOperation Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (IsLocked) return null;
            if (!_operationBuffer.TryUndo(out var operation)) return null;
            operation.Undo(level, meta, ref levelState);
            ResyncIfPrefabScoped(operation, level, ref levelState);
            _appliedCount++;
            _operationBuffer.NotifyApplied();
            _undoApplied.OnNext(operation);
            _anyApplied.OnNext(operation);
            return operation;
        }

        // ONE STEP OF A HISTORY JUMP, and it exists as its own entry point for two reasons. It is the
        // one path allowed to run while IsLocked, being what holds the lock; and it is driven from
        // Services.GameEditor across frames, which Undo/Redo cannot be - a `ref LevelState` parameter
        // cannot cross an `await`, so the loop has to live where GameData does and call back in here
        // once per frame.
        //
        // `notify` suppresses the SUBJECTS alone, never ResyncIfPrefabScoped: a resync is part of
        // applying an operation, not part of reporting it. The caller passes false for every
        // operation but the last of a batch, so a batch costs one timeline rebuild instead of N.

        /// <summary> Applies one operation toward <paramref name="target"/>. False once there. </summary>
        public bool TryStepJump(OperationNode target, Level level, LevelMeta meta, ref LevelState levelState,
            bool notify = true)
        {
            if (!_operationBuffer.TryStepToward(target, out var operation, out var isUndo)) return false;

            if (isUndo) operation.Undo(level, meta, ref levelState);
            else operation.Redo(level, meta, ref levelState);

            ResyncIfPrefabScoped(operation, level, ref levelState);
            _appliedCount++;
            _operationBuffer.NotifyApplied(); // the history position moved, whether or not reported

            if (!notify) return true;

            if (isUndo) _undoApplied.OnNext(operation);
            else _redoApplied.OnNext(operation);
            _anyApplied.OnNext(operation);
            return true;
        }

        // A LABEL MAY NOT TAKE DOWN THE EDIT IT LABELS. Describe walks whatever the operation
        // holds - a cached object, a scope, a value of the author's own - and one of those being
        // null is a cosmetic defect in a history row, not a reason for the edit that already
        // applied to throw on its way out. So it is caught here rather than guarded at 216 call
        // sites, and the exception is reported where every other editor problem is.
        private static string SafeDescribe(LevelEditorOperation operation, Level level)
        {
            try
            {
                return operation.Describe(level);
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<LevelEditor>(
                    $"Describe failed for {operation.OperationNameKey}: {exception.Message}");
                return null;
            }
        }

        // Two distinct, non-exclusive cases - BEFORE UndoApplied/RedoApplied/AnyApplied fire, not
        // via a separate reactive subscriber to those same events (UniRx Subject subscriber order
        // across independent services - LevelTimelineView, PrefabTimelineView, LocalTimelineView,
        // ... - is not guaranteed, so a reactive resync could run after another AnyApplied listener
        // already rebuilt off stale/incomplete materialized data). Resync is a pure function of a
        // template's current content, so both cases also correctly cover Undo.
        //
        // The two cases traverse an OpGroup DIFFERENTLY, and the asymmetry is deliberate. Case 1
        // stays top-level only: EditorExtensions.Execute pins the identical TargetScope onto a
        // group AND every one of its children, so recursing there would run the same whole-template
        // Resync once per child. Case 2 must recurse, because a group's children are what carry the
        // IObjectTargetedOperation identity - OpGroup implements only ICompositeOperation, since
        // TargetObjectId is singular and a group has no single target.
        //
        // The PrefabId de-duplication is a requirement rather than an optimization: a 50-object
        // multi-drag containing ten placements of one prefab would otherwise run ten full template
        // resyncs per group, and again on every Undo and Redo of it.
        private void ResyncIfPrefabScoped(LevelEditorOperation operation, Level level, ref LevelState levelState)
        {
            _resyncedPrefabs.Clear();

            // 1. The edit landed INSIDE a Prefab template (TargetScope pinned to that Prefab - see
            //    LevelEditorOperation.TargetScope's own doc comment) - fan out to every placement
            //    referencing it.
            if (operation.TargetScope is Prefab editedTemplate)
                ResyncOnce(operation.PrefabMaterializer, editedTemplate.PrefabId, level, ref levelState);

            // 3. The edit changed a template as a RESOURCE, from outside Prefab Mode - today that is
            //    OpLevelUpdatePrefabResource writing Prefab.Root.Name, which every placement of that
            //    template carries a copy of (see Prefab.Root). It has no TargetScope to key off, so
            //    it names its template through IPrefabTargetedOperation instead. Not recursed into a
            //    group, for case 1's reason: the de-duplication below is what makes that safe either
            //    way, but a resource edit is never one of a batch pinned to a scope.
            if (operation is IPrefabTargetedOperation targetedPrefab)
                ResyncOnce(operation.PrefabMaterializer, targetedPrefab.TargetPrefabId, level, ref levelState);

            ResyncTargetedPlacements(operation, level, ref levelState);
        }

        // 2. The edit changed a PLACEMENT's OWN fields directly (dragging it in LevelTimelineView,
        //    editing it via Inspector while its root row is selected in Prefab Mode - see
        //    IObjectTargetedOperation/EditorExtensions.Execute's host-scope redirect) - its own
        //    materialization anchor (PrefabMaterializer.ApplyPlacementFrameOffset reads
        //    placement.Span.StartFrame) just moved, so its materialized children need refreshing
        //    even though nothing inside the referenced template itself changed.
        //
        // 2b. THE SAME CASE ONE STEP DOWN THE HIERARCHY, and reading the target alone missed all of
        //    it: a move CARRIES its descendants (OpLevelObjectMove.CollectCarried), so dragging an
        //    ordinary group moves every placement under it without any operation naming one. See
        //    ICarryingOperation for what that cost.
        private void ResyncTargetedPlacements(LevelEditorOperation operation, Level level, ref LevelState levelState)
        {
            if (operation is ICompositeOperation composite)
            {
                var children = composite.Children;
                for (var i = 0; i < children.Count; i++)
                    ResyncTargetedPlacements(children[i], level, ref levelState);
                return;
            }

            var scope = operation.TargetScope ?? level.Game;

            if (operation is IObjectTargetedOperation targeted
                && scope.Objects.TryGetValue(targeted.TargetObjectId, out var obj)
                && obj is PrefabObject placement)
                ResyncOnce(operation.PrefabMaterializer, placement.PrefabId, level, ref levelState);

            if (operation is not ICarryingOperation carrying) return;

            var carried = carrying.CarriedObjectIds;
            for (var i = 0; i < carried.Count; i++)
            {
                if (scope.Objects.TryGetValue(carried[i], out var carriedObj)
                    && carriedObj is PrefabObject carriedPlacement)
                    ResyncOnce(operation.PrefabMaterializer, carriedPlacement.PrefabId, level, ref levelState);
            }
        }

        private void ResyncOnce(PrefabMaterializer materializer, PrefabId prefabId, Level level,
            ref LevelState levelState)
        {
            if (!_resyncedPrefabs.Add(prefabId)) return;
            materializer.Resync(prefabId, level, ref levelState);
        }

        // The two release loops that used to be here are gone: walking the undo and redo paths only
        // ever reached the line the author was standing on, and every abandoned branch would have
        // leaked. OperationGraph owns its operations and releases all of them, branches included.
        public void Clear()
        {
            _operationBuffer.Clear();
            _appliedCount++;
        }

        // ONE INDEX FOR EVERY READ-ONLY UI PASS OF ONE EDIT. The inspectors and the Local timeline ask
        // "which placement owns this copy" per selected object, per override field and per key lane,
        // and each answer used to be a scan of the whole scope. The validity key is the epoch (moved
        // by every applied operation and by Clear), the scope instance and its object count: every
        // writer of Objects/ObjectIds during a session runs inside an operation - the operations
        // themselves, PrefabMaterializer, generators through OpRunGenerator - and a level load brings
        // a new scope instance. The count only catches a writer that breaks that rule. Operations
        // never use this index: they mutate the very scope it describes while they run.

        /// <summary> The copy -> placement index for <paramref name="scope"/>, rebuilt at most once per
        /// applied operation. Read-only UI use only; null for a null scope. </summary>
        public PlacementOwnerIndex GetPlacementOwners(IObjectScope scope)
        {
            if (scope?.Objects == null) return null;

            var count = scope.Objects.Count;
            if (_ownersEpoch == _appliedCount && ReferenceEquals(_ownersScope, scope) && _ownersCount == count)
                return _owners;

            _owners.Build(scope);
            _ownersEpoch = _appliedCount;
            _ownersScope = scope;
            _ownersCount = count;
            return _owners;
        }
    }
}