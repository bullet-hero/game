using BH.SDK.Models.SettingGroups;
using System;
using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.Core.Utils;
using BH.GameEditor.Base;
using UniRx;

namespace BH.GameEditor.Services
{
    // A FACADE OVER `OperationGraph` SINCE THE TREE LANDED, and deliberately still called a buffer:
    // every consumer (EditorView's undo/redo buttons, LevelDirtyService, AutosaveService) asks it the
    // same four questions it always did, and none of them has any business knowing there are branches
    // now. `Graph` is the one new door, for the history tab and for the jump driver.
    //
    // The two CircularBuffers this replaced could not keep a branch at all - `Add` released the whole
    // redo tail into OperationPool, which Reset()s it. See OperationGraph's own header.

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

        // BufferUpdated FIRES ONCE THE OPERATION HAS RUN, NOT WHEN THE POINTER MOVES. The pointer has
        // to move first - Undo cannot know which operation to revert until it does - and firing there
        // handed every listener the level as it was BEFORE the edit: LevelDurationSyncService
        // mirrored the previous length, one edit behind. So Add/TryUndo/TryRedo/TryStepToward only
        // move the pointer, and whoever applies the operation (LevelEditor) calls NotifyApplied after.

        /// <summary> Fires after every applied change of the tree or of the position in it, and on
        /// Clear. The level already reflects the change. </summary>
        public IObservable<Unit> BufferUpdated => _bufferUpdated;

        /// <summary> Announces a change moved by Add/TryUndo/TryRedo/TryStepToward, once its
        /// operation has been applied. </summary>
        public void NotifyApplied() => _bufferUpdated.OnNext(Unit.Default);

        public bool IsDirty => _graph.IsDirty;

        // BOTH capacities are the AUTHOR's (UserSettings.GameEditor.Savings, HistoryLength beside
        // HistoryObjects), read here and not again: a SESSION's history is one tree, and resizing it
        // mid-session would have to decide which branch to drop, which is a content decision nothing
        // here is entitled to make. A change therefore reaches the next time the editor opens, which
        // is also when the tree it would resize is empty.
        //
        // The object one is resolved against the DEVICE on the way in - a negative HistoryObjects
        // means "let the device decide" - and the platform is a parameter rather than a read off the
        // engine, so this class stays constructible in a test with no player. Core's
        // HistoryBudgetPlanner is where that decision actually lives.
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