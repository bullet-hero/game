using BH.SDK.Models.SettingGroups;
using System;
using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.Core.Utils;
using BH.GameEditor.Base;
using UniRx;

namespace BH.GameEditor.Services
{
    // A facade over OperationGraph, still called a buffer: consumers ask the same four questions and need not
    // know about branches. `Graph` is the one new door, for the History tab and the jump driver.

    /// <summary> Undo/redo over the session's operation tree, plus the save-point bookkeeping every
    /// unsaved-changes indicator reads. </summary>
    public class OperationBuffer : IDisposable
    {
        private readonly OperationGraph _graph;

        private readonly Subject<Unit> _bufferUpdated = new();

        /// <summary> How many nodes the history holds before it starts evicting. </summary>
        public int Length => _graph.Capacity;

        /// <summary> The tree itself - what the history tab draws and what a jump walks. </summary>
        public OperationGraph Graph => _graph;

        /// <summary> Where the author stands in it. </summary>
        public OperationNode Current => _graph.Current;

        /// <summary> Every operation between the root and <see cref="Current"/>, oldest first. </summary>
        public IEnumerable<LevelEditorOperation> UndoBuffer
        {
            get
            {
                var path = new List<LevelEditorOperation>(_graph.UndoCount);
                for (var node = _graph.Current; node != null && node != _graph.Root; node = node.Parent)
                    path.Add(node.Operation);
                path.Reverse();
                return path;
            }
        }

        /// <summary> The preferred branch below <see cref="Current"/>, nearest first. </summary>
        public IEnumerable<LevelEditorOperation> RedoBuffer
        {
            get
            {
                for (var node = _graph.Current.PreferredChild; node != null; node = node.PreferredChild)
                    yield return node.Operation;
            }
        }

        public int UndoCount => _graph.UndoCount;
        public int RedoCount => _graph.RedoCount;

        public bool CanUndo => _graph.CanUndo;
        public bool CanRedo => _graph.CanRedo;

        // BufferUpdated fires once the operation HAS RUN, not when the pointer moves: callers (LevelEditor)
        // call NotifyApplied after applying (Docs/Architecture/OPERATION_GRAPH.md).

        /// <summary> Fires after every applied change of the tree or of the position in it, and on
        /// Clear. The level already reflects the change. </summary>
        public IObservable<Unit> BufferUpdated => _bufferUpdated;

        /// <summary> Announces a change moved by Add/TryUndo/TryRedo/TryStepToward, once its
        /// operation has been applied. </summary>
        public void NotifyApplied() => _bufferUpdated.OnNext(Unit.Default);

        public bool IsDirty => _graph.IsDirty;

        // Both capacities are the author's (UserSettings.GameEditor.Savings), read once: resizing a live tree
        // is a content decision. The object one is resolved against the device (HistoryBudgetPlanner); the
        // platform is a parameter, so this is testable. Docs/Architecture/OPERATION_GRAPH.md
        public OperationBuffer(OperationPool operationPool, GameEditorSettings editorSettings,
            PlatformKind platform)
        {
            _graph = new OperationGraph(operationPool, editorSettings.Savings.HistoryLength,
                HistoryBudgetPlanner.Resolve(editorSettings.Savings.HistoryObjects, platform));
        }

        public void ResetDirty() => _graph.ResetDirty();

        /// <summary> Records an applied operation. Whatever branch already grew from here is KEPT -
        /// that is the whole difference from the redo stack this replaced. </summary>
        public void Add(LevelEditorOperation operation)
        {
            _graph.Add(operation);
        }

        /// <summary> Takes back the node the last <see cref="Add"/> recorded - see
        /// <see cref="OperationGraph.TryRetractLast"/>. The caller owns the operation again on true.
        /// </summary>
        public bool TryRetractLast() => _graph.TryRetractLast();

        public LevelEditorOperation Undo()
        {
            TryUndo(out var operation);
            return operation;
        }

        public LevelEditorOperation Redo()
        {
            TryRedo(out var operation);
            return operation;
        }

        public bool TryUndo(out LevelEditorOperation operation)
        {
            return _graph.TryUndo(out operation);
        }

        public bool TryRedo(out LevelEditorOperation operation)
        {
            return _graph.TryRedo(out operation);
        }

        /// <summary> Moves one operation toward <paramref name="target"/> - the history tab's jump,
        /// one step per frame. False once there or when the target has been evicted. </summary>
        public bool TryStepToward(OperationNode target, out LevelEditorOperation operation, out bool isUndo)
        {
            return _graph.TryStepToward(target, out operation, out isUndo);
        }

        public void Clear()
        {
            _graph.Clear();
            _bufferUpdated.OnNext(Unit.Default);
        }

        public void Dispose()
        {
            _graph.Dispose();
            _bufferUpdated.Dispose();
        }
    }
}