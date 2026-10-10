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

        // UndoApplied/RedoApplied are history stepping only (Ctrl+Z/Ctrl+Y, a jump); a fresh Execute fires
        // AnyApplied alone, which is what every follower of "the level changed" listens to.
        private readonly Subject<LevelEditorOperation> _undoApplied = new();
        private readonly Subject<LevelEditorOperation> _redoApplied = new();
        private readonly Subject<LevelEditorOperation> _anyApplied = new();

        public IObservable<LevelEditorOperation> UndoApplied => _undoApplied;
        public IObservable<LevelEditorOperation> RedoApplied => _redoApplied;
        public IObservable<LevelEditorOperation> AnyApplied => _anyApplied;

        // The read-only gate sits here, not on buttons (BusyGateService's reason): a disabled button says
        // nothing to a keybinding, the palette or a gizmo drag. Set by EditorReadOnlyService during a history
        // jump; TryStepJump is NOT gated, it holds the lock.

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

        // A REFUSED OPERATION IS RELEASED, NEVER JUST DROPPED: every caller rents from OperationPool first.
        // Recorded BEFORE Redo (the budget lag, OperationGraph.RetainedObjects); a throw or a refusal
        // retracts the node again, so neither leaves a history step behind.

        /// <summary> Applies and records <paramref name="operation"/>. False when it was locked out or
        /// refused - the operation is released then, so the caller must not read it afterwards. </summary>
        public bool Execute(LevelEditorOperation operation, Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (IsLocked)
            {
                _operationPool.Release(operation);
                return false;
            }

            _operationBuffer.Add(operation);

            try
            {
                operation.Redo(level, meta, ref levelState);
            }
            catch (Exception exception)
            {
                BHLogger.LogError<LevelEditor>($"Execute {operation.OperationNameKey} threw: {exception}");
                Retract(operation);
                throw;
            }

            if (operation.WasRefused)
            {
                BHLogger.Log<LevelEditor>($"Refused {operation.OperationNameKey}");
                Retract(operation);
                return false;
            }

            ResyncIfPrefabScoped(operation, level, ref levelState);
            _appliedCount++;

            // After Redo and only here (see Describe): Undo/Redo reuse the stored details, as asking again
            // would read the state just reverted.
            var node = _operationBuffer.Graph.Current;
            if (node != null) node.Details = SafeDescribe(operation, level);

            _operationBuffer.NotifyApplied();

            BHLogger.Log<LevelEditor>($"Execute {operation.OperationNameKey}");
            _anyApplied.OnNext(operation);
            return true;
        }

        // Released only when the node really left the graph: a node Trim already made the root has had its
        // operation released by the graph, and a second release would hand one instance out twice.
        private void Retract(LevelEditorOperation operation)
        {
            if (_operationBuffer.TryRetractLast()) _operationPool.Release(operation);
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

        // One step of a history jump: the one path allowed while IsLocked, driven across frames from
        // Services.GameEditor (a `ref LevelState` cannot cross an await). `notify` suppresses the SUBJECTS
        // only, never the prefab resync; false for all but the last of a batch.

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

        // A label may not take down the edit it labels: Describe walks arbitrary cached data, so it is caught
        // here rather than guarded at every call site.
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

        // Runs BEFORE the subjects fire (subscriber order across services is not guaranteed); Resync is a
        // pure function of the template, so Undo is covered. Case 1 stays top-level on an OpGroup (scope
        // pinned on group AND children), case 2 recurses. PrefabId de-duplication is required.
        private void ResyncIfPrefabScoped(LevelEditorOperation operation, Level level, ref LevelState levelState)
        {
            _resyncedPrefabs.Clear();

            // 1. The edit landed INSIDE a Prefab template (TargetScope pinned to that Prefab - see
            //    LevelEditorOperation.TargetScope's own doc comment) - fan out to every placement
            //    referencing it.
            if (operation.TargetScope is Prefab editedTemplate)
                ResyncOnce(operation.PrefabMaterializer, editedTemplate.PrefabId, level, ref levelState);

            // 3. The edit changed a template as a RESOURCE (OpLevelUpdatePrefabResource renames Prefab.Root,
            // copied into    every placement); it names the template via IPrefabTargetedOperation. Not
            // recursed into a group.
            if (operation is IPrefabTargetedOperation targetedPrefab)
                ResyncOnce(operation.PrefabMaterializer, targetedPrefab.TargetPrefabId, level, ref levelState);

            ResyncTargetedPlacements(operation, level, ref levelState);
        }

        // 2. A PLACEMENT's OWN fields changed (a drag, an Inspector edit): its anchor
        // (ApplyPlacementFrameOffset reads Span.StartFrame) moved, so its children refresh. 2b. One level
        // down: a move CARRIES descendants (ICarryingOperation).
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

        // One copy -> placement index per edit for every read-only UI pass (a scan per object, field and lane
        // otherwise). Key = epoch (each applied op and Clear), scope instance, object count. Operations never
        // use it: they mutate the very scope it describes.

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