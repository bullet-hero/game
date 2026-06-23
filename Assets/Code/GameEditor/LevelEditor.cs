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

        public void Execute(ILevelOperation operation, Level level, LevelMeta meta, ref LevelState levelState)
        {
            _operationBuffer.Add(operation);
            
            if (operation.ActiveLevel)
                operation.Redo(level);
            if (operation.ActiveMeta)
                operation.Redo(meta);
            if (operation.ActiveLevelState)
                operation.Redo(ref levelState);
        }
        public ILevelOperation Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryRedo(out var operation)) return null;
            
            if (operation.ActiveLevel)
                operation.Redo(level);
            if (operation.ActiveMeta)
                operation.Redo(meta);
            if (operation.ActiveLevelState)
                operation.Redo(ref levelState);
            return operation;
        }
        public ILevelOperation Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryUndo(out var operation)) return null;
            
            if (operation.ActiveLevel)
                operation.Undo(level);
            if (operation.ActiveMeta)
                operation.Undo(meta);
            if (operation.ActiveLevelState)
                operation.Undo(ref levelState);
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