using System;
using BH.GameEditor.Operations.Services;
using BH.SDK.Models;
using Core;
using Core.Interfaces;
using Core.Models;

namespace BH.GameEditor
{
    public class LevelEditor : IDisposable
    {
        private readonly Level _level;
        private readonly LevelState _levelState;
        private readonly OperationBuffer _operationBuffer;

        public LevelEditor(Level level, LevelState levelState, OperationBuffer operationBuffer)
        {
            _level = level;
            _levelState = levelState;
            _operationBuffer = operationBuffer;
        }
        public void Dispose()
        {
            // TODO release managed resources here
        }

        public void Execute(ILevelOperation operation)
        {
            _operationBuffer.Add(operation);
            operation.Redo(_level);
            operation.Redo(_levelState);
        }
        public bool Redo()
        {
            if (!_operationBuffer.TryRedo(out var operation))
                return false;
            
            operation.Redo(_level);
            operation.Redo(_levelState);
            return true;
        }
        public bool Undo()
        {
            if (!_operationBuffer.TryUndo(out var operation))
                return false;
            
            operation.Undo(_level);
            operation.Undo(_levelState);
            return true;
        }
    }
}