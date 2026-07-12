using System;
using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.Shared.Logging;
using UniRx;

namespace BH.GameEditor
{
    public class LevelEditor : IDisposable
    {
        private readonly OperationBuffer _operationBuffer;
        private readonly OperationPool _operationPool;

        private readonly Subject<LevelEditorOperation> _undoApplied = new();
        private readonly Subject<LevelEditorOperation> _redoApplied = new();
        private readonly Subject<LevelEditorOperation> _anyApplied = new();

        public IObservable<LevelEditorOperation> UndoApplied => _undoApplied;
        public IObservable<LevelEditorOperation> RedoApplied => _redoApplied;
        public IObservable<LevelEditorOperation> AnyApplied => _anyApplied;
        
        public LevelEditor(OperationBuffer operationBuffer, OperationPool operationPool)
        {
            _operationBuffer = operationBuffer;
            _operationPool = operationPool;
        }
        public void Dispose()
        {
            _undoApplied.Dispose();
            _redoApplied.Dispose();
            _anyApplied.Dispose();
        }

        public void Execute(LevelEditorOperation operation, Level level, LevelMeta meta, ref LevelState levelState)
        {
            _operationBuffer.Add(operation);
            operation.Redo(level, meta, ref levelState);
            BHLogger.Log<LevelEditor>($"Execute {operation.OperationNameKey}");
            _redoApplied.OnNext(operation);
            _anyApplied.OnNext(operation);
        }
        public LevelEditorOperation Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryRedo(out var operation)) return null;
            operation.Redo(level, meta, ref levelState);
            _redoApplied.OnNext(operation);
            _anyApplied.OnNext(operation);
            return operation;
        }
        public LevelEditorOperation Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryUndo(out var operation)) return null;
            operation.Undo(level, meta, ref levelState);
            _undoApplied.OnNext(operation);
            _anyApplied.OnNext(operation);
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