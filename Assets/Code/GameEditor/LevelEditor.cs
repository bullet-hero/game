using System;
using BH.GameEditor.Operations.Services;
using BHSDK.Models;
using Core;
using Core.Interfaces;
using Core.Models;

namespace BH.GameEditor
{
    public class LevelEditor : IDisposable
    {
        private readonly Level _level;
        private readonly LevelInstance _levelInstance;
        private readonly OperationBuffer _operationBuffer;

        public LevelEditor(Level level, LevelInstance levelInstance, OperationBuffer operationBuffer)
        {
            _level = level;
            _levelInstance = levelInstance;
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
            operation.Redo(_levelInstance);
        }
        public bool Redo()
        {
            if (!_operationBuffer.TryRedo(out var operation))
                return false;
            
            operation.Redo(_level);
            operation.Redo(_levelInstance);
            return true;
        }
        public bool Undo()
        {
            if (!_operationBuffer.TryUndo(out var operation))
                return false;
            
            operation.Undo(_level);
            operation.Undo(_levelInstance);
            return true;
        }
    }
}