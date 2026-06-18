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

        public void Execute(ILevelOperation operation, Level level, ref LevelState levelState)
        {
            _operationBuffer.Add(operation);
            operation.Redo(level);
            operation.Redo(ref levelState);
        }
        public bool Redo(Level level, ref LevelState levelState)
        {
            if (!_operationBuffer.TryRedo(out var operation))
                return false;
            
            operation.Redo(level);
            operation.Redo(ref levelState);
            return true;
        }
        public bool Undo(Level level, ref LevelState levelState)
        {
            if (!_operationBuffer.TryUndo(out var operation))
                return false;
            
            operation.Undo(level);
            operation.Undo(ref levelState);
            return true;
        }
    }
}