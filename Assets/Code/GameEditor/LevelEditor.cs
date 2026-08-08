using System;
using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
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
            ResyncIfPrefabScoped(operation, level, ref levelState);
            BHLogger.Log<LevelEditor>($"Execute {operation.OperationNameKey}");
            _redoApplied.OnNext(operation);
            _anyApplied.OnNext(operation);
        }
        public LevelEditorOperation Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryRedo(out var operation)) return null;
            operation.Redo(level, meta, ref levelState);
            ResyncIfPrefabScoped(operation, level, ref levelState);
            _redoApplied.OnNext(operation);
            _anyApplied.OnNext(operation);
            return operation;
        }
        public LevelEditorOperation Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_operationBuffer.TryUndo(out var operation)) return null;
            operation.Undo(level, meta, ref levelState);
            ResyncIfPrefabScoped(operation, level, ref levelState);
            _undoApplied.OnNext(operation);
            _anyApplied.OnNext(operation);
            return operation;
        }

        // Two distinct, non-exclusive cases - BEFORE UndoApplied/RedoApplied/AnyApplied fire, not
        // via a separate reactive subscriber to those same events (UniRx Subject subscriber order
        // across independent services - LevelTimelineView, PrefabTimelineView, LocalTimelineView,
        // ... - is not guaranteed, so a reactive resync could run after another AnyApplied listener
        // already rebuilt off stale/incomplete materialized data). Resync is a pure function of a
        // template's current content, so both cases also correctly cover Undo.
        private static void ResyncIfPrefabScoped(LevelEditorOperation operation, Level level, ref LevelState levelState)
        {
            // 1. The edit landed INSIDE a Prefab template (TargetScope pinned to that Prefab - see
            //    LevelEditorOperation.TargetScope's own doc comment) - fan out to every placement
            //    referencing it.
            if (operation.TargetScope is Prefab editedTemplate)
                operation.PrefabMaterializer.Resync(editedTemplate.PrefabId, level, ref levelState);

            // 2. The edit changed a PLACEMENT's OWN fields directly (dragging it in
            //    LevelTimelineView, editing it via Inspector while its root row is selected in
            //    Prefab Mode - see IObjectTargetedOperation/EditorExtensions.Execute's host-scope
            //    redirect) - its own materialization anchor (PrefabMaterializer.
            //    ApplyPlacementFrameOffset reads placement.Span.StartFrame) just moved, so its
            //    materialized children need refreshing even though nothing inside the referenced
            //    template itself changed.
            if (operation is IObjectTargetedOperation targeted
                && (operation.TargetScope ?? level.Game).Objects.TryGetValue(targeted.TargetObjectId, out var obj)
                && obj is PrefabObject placement)
                operation.PrefabMaterializer.Resync(placement.PrefabId, level, ref levelState);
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