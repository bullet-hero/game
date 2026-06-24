using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using UniRx;

namespace BH.GameEditor
{
    public class LevelEditor
    {
        private readonly OperationBuffer _operationBuffer;
        private readonly OperationPool _operationPool;
        
        public LevelEditor(OperationBuffer operationBuffer, OperationPool operationPool)
        {
            _operationBuffer = operationBuffer;
            _operationPool = operationPool;
        }

        public void Execute(LevelEditorOperation operation, Level level, LevelMeta meta, ref LevelState levelState)
        {
            _operationBuffer.Add(operation);
            operation.Redo(level, meta, ref levelState);
        }
        public LevelEditorOperation Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryRedo(out var operation)) return null;
            operation.Redo(level, meta, ref levelState);
            return operation;
        }
        public LevelEditorOperation Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryUndo(out var operation)) return null;
            operation.Undo(level, meta, ref levelState);
            return operation;
        }
        public void Clear()
        {
            foreach (var operation in _operationBuffer.UndoBuffer)
                _operationPool.Release(operation);
            foreach (var operation in _operationBuffer.RedoBuffer)
                _operationPool.Release(operation);
            
            _operationBuffer.Clear();
        }
    }
}