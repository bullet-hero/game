using System;
using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.Shared.Collections;
using UniRx;

namespace BH.GameEditor.Services
{
    public class OperationBuffer : IDisposable
    {
        private readonly CircularBuffer<LevelEditorOperation> _bufferUndo;
        private readonly CircularBuffer<LevelEditorOperation> _bufferRedo;
        
        public int Length { get; }
        public IEnumerable<LevelEditorOperation> UndoBuffer => _bufferUndo;
        public IEnumerable<LevelEditorOperation> RedoBuffer => _bufferRedo;

        public int UndoCount => _bufferUndo.Count;
        public int RedoCount => _bufferRedo.Count;
        
        public bool CanUndo => !_bufferUndo.IsEmpty;
        public bool CanRedo => !_bufferRedo.IsEmpty;

        private int _dirtyUndoCountCached;
        private bool _dirtyBranchChanged;
        
        private readonly Subject<Unit> _bufferUpdated = new();
        public IObservable<Unit> BufferUpdated => _bufferUpdated;
        
        public bool IsDirty => _dirtyBranchChanged || UndoCount != _dirtyUndoCountCached;
        
        private readonly OperationPool _operationPool;

        public OperationBuffer(LevelEditorSettings levelEditorSettings, OperationPool operationPool)
        {
            _operationPool = operationPool;

            Length = levelEditorSettings.OperationBufferLength;
            _bufferUndo = new CircularBuffer<LevelEditorOperation>(Length);
            _bufferRedo = new CircularBuffer<LevelEditorOperation>(Length);
        }

        public void ResetDirty()
        {
            _dirtyUndoCountCached = UndoCount;
            _dirtyBranchChanged = false;
        }

        // Everything this method drops is unreachable from here on, so it goes back to the pool
        // rather than being left to the GC. That matters more than it looks: an OpGroup holds N
        // rented children, so one evicted entry can be a whole multi-object edit's worth of pooled
        // instances (OperationPool.Release recurses into them).
        public void Add(LevelEditorOperation operation)
        {
            if (!_bufferRedo.IsEmpty)
            {
                if (_bufferUndo.Count < _dirtyUndoCountCached) // If dirty point in redo buffer
                    _dirtyBranchChanged = true; // not dirty point doesn't exist anymore

                // TODO save previous branch before clearing (create new buffer) (feature for editor)
                foreach (var discarded in _bufferRedo)
                    _operationPool.Release(discarded);
                _bufferRedo.Clear();
            }

            if (_bufferUndo.IsFull)
            {
                _operationPool.Release(_bufferUndo.Dequeue()); // remove most oldest element
                // Once the ring buffer is full, Count is pinned at Length across every future
                // Add (dequeue then push nets to the same Count) - IsDirty's UndoCount !=
                // _dirtyUndoCountCached comparison can never see a change again this way, so
                // every edit past capacity would silently read as "not dirty" forever. Evicting
                // an entry means the save checkpoint's position can no longer be trusted via
                // Count alone, so treat it the same as the redo-branch-changed case above.
                _dirtyBranchChanged = true;
            }
            _bufferUndo.Push(operation);

            _bufferUpdated.OnNext(Unit.Default);
        }
        
        public LevelEditorOperation Undo()
        {
            var operation = _bufferUndo.Pop();
            
            if (_bufferRedo.IsFull)
                _bufferRedo.Dequeue(); // remove most oldest element
            _bufferRedo.Push(operation);
            
            _bufferUpdated.OnNext(Unit.Default);
            return operation;
        }
        public LevelEditorOperation Redo()
        {
            var operation = _bufferRedo.Pop();
            
            if (_bufferUndo.IsFull)
                _bufferUndo.Dequeue(); // remove most oldest element
            _bufferUndo.Push(operation);
            
            _bufferUpdated.OnNext(Unit.Default);
            return operation;
        }

        public bool TryUndo(out LevelEditorOperation operation)
        {
            if (_bufferUndo.IsEmpty)
            {
                operation = null;
                return false;
            }
            
            operation = Undo();
            return true;
        }
        public bool TryRedo(out LevelEditorOperation operation)
        {
            if (_bufferRedo.IsEmpty)
            {
                operation = null;
                return false;
            }
            
            operation = Redo();
            return true;
        }
        
        public void Clear()
        {
            _bufferUndo.Clear();
            _bufferRedo.Clear();
            
            ResetDirty();
            _bufferUpdated.OnNext(Unit.Default);
        }
        public void Dispose()
        {
            foreach (var operation in _bufferUndo)
                operation.Dispose();
            foreach (var operation in _bufferRedo)
                operation.Dispose();
            
            Clear();
        }
    }
}