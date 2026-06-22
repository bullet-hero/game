using System;
using BH.Core;
using BH.Core.Interfaces;
using BH.GameEditor.Services;
using BH.SDK.Models;

namespace BH.GameEditor
{
    public class LevelEditor : IDisposable
    {
        private readonly OperationBuffer _operationBuffer;

        public LevelEditor(OperationBuffer operationBuffer)
        {
            _operationBuffer = operationBuffer;
        }
        public void Dispose()
        {
            // TODO release managed resources here
        }

        public void Execute(ILevelOperation operation, Level level, LevelMeta meta, ref LevelState levelState)
        {
            _operationBuffer.Add(operation);
            operation.Redo(level, meta);
            operation.Redo(ref levelState);
        }
        public bool Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryRedo(out var operation))
                return false;
            
            operation.Redo(level, meta);
            operation.Redo(ref levelState);
            return true;
        }
        public bool Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryUndo(out var operation))
                return false;
            
            operation.Undo(level, meta);
            operation.Undo(ref levelState);
            return true;
        }
    }
}