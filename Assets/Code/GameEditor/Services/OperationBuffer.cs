using System.Collections.Generic;
using BH.Core.Interfaces;
using BH.Shared;
using BH.Shared.Collections;

namespace BH.GameEditor.Services
{
    public class OperationBuffer
    {
        private readonly CircularBuffer<ILevelOperation> _bufferUndo;
        private readonly CircularBuffer<ILevelOperation> _bufferRedo;
        
        public int Length { get; }
        public IEnumerable<ILevelOperation> BufferUndo => _bufferUndo;
        public IEnumerable<ILevelOperation> BufferRedo => _bufferRedo;

        public OperationBuffer(LevelEditorSettings levelEditorSettings)
        {
            Length = levelEditorSettings.OperationBufferLength;
            _bufferUndo = new CircularBuffer<ILevelOperation>(Length);
            _bufferRedo = new CircularBuffer<ILevelOperation>(Length);
        }
        
        public bool CanUndo => !_bufferUndo.IsEmpty;
        public bool CanRedo => !_bufferRedo.IsEmpty;

        public void Add(ILevelOperation operation)
        {
            if (!_bufferUndo.IsEmpty)
            {
                // TODO save previous branch before clearing (create new buffer) (feature for editor)
                _bufferRedo.Clear();
            }
            _bufferUndo.Enqueue(operation);
        }
        
        public ILevelOperation Undo()
        {
            var operation = _bufferUndo.Dequeue();
            _bufferRedo.Enqueue(operation);
            return operation;
        }
        public ILevelOperation Redo()
        {
            var operation = _bufferRedo.Dequeue();
            _bufferUndo.Enqueue(operation);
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
        }
    }
}