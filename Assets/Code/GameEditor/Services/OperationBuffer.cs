using System;
using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.Shared;
using BH.Shared.Collections;
using UniRx;

namespace BH.GameEditor.Services
{
    public class OperationBuffer : IDisposable
    {
        private readonly CircularBuffer<ILevelOperation> _bufferUndo;
        private readonly CircularBuffer<ILevelOperation> _bufferRedo;
        
        public int Length { get; }
        public IEnumerable<ILevelOperation> UndoBuffer => _bufferUndo;
        public IEnumerable<ILevelOperation> RedoBuffer => _bufferRedo;

        public int UndoCount => _bufferUndo.Count;
        public int RedoCount => _bufferRedo.Count;
        
        public bool CanUndo => !_bufferUndo.IsEmpty;
        public bool CanRedo => !_bufferRedo.IsEmpty;

        private int _dirtyUndoCountCached;
        private bool _dirtyBranchChanged;
        
        private readonly Subject<Unit> _bufferUpdated = new();
        public IObservable<Unit> BufferUpdated => _bufferUpdated;
        
        public bool IsDirty => _dirtyBranchChanged || UndoCount != _dirtyUndoCountCached;
        
        public OperationBuffer(LevelEditorSettings levelEditorSettings)
        {
            Length = levelEditorSettings.OperationBufferLength;
            _bufferUndo = new CircularBuffer<ILevelOperation>(Length);
            _bufferRedo = new CircularBuffer<ILevelOperation>(Length);
        }

        public void ResetDirty()
        {
            _dirtyUndoCountCached = UndoCount;
            _dirtyBranchChanged = false;
        }

        public void Add(ILevelOperation operation)
        {
            if (!_bufferRedo.IsEmpty)
            {
                if (_bufferUndo.Count < _dirtyUndoCountCached) // If dirty point in redo buffer
                    _dirtyBranchChanged = true; // not dirty point doesn't exist anymore
                
                // TODO save previous branch before clearing (create new buffer) (feature for editor)
                _bufferRedo.Clear();
            }
            _bufferUndo.Enqueue(operation);
            _bufferUpdated.OnNext(Unit.Default);
        }
        
        public ILevelOperation Undo()
        {
            var operation = _bufferUndo.Dequeue();
            _bufferRedo.Enqueue(operation);
            _bufferUpdated.OnNext(Unit.Default);
            return operation;
        }
        public ILevelOperation Redo()
        {
            var operation = _bufferRedo.Dequeue();
            _bufferUndo.Enqueue(operation);
            _bufferUpdated.OnNext(Unit.Default);
            return operation;
        }

        public bool TryUndo(out ILevelOperation operation)
        {
            if (_bufferUndo.IsEmpty)
            {
                operation = null;
                return false;
            }
            
            operation = Undo();
            return true;
        }
        public bool TryRedo(out ILevelOperation operation)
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