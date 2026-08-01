using System;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.SDK.Models.Objects;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // Every edit landing inside a prefab template (Prefab Mode - see PrefabModeService) needs to
    // fan out to every existing placement of that prefab anywhere in the level, recursively (see
    // PrefabMaterializer.Resync's own doc comment). Rather than threading PrefabMaterializer through
    // Utils/EditorExtensions.Execute/Undo/Redo - the single static choke point ~every operation in
    // this whole assembly already calls, which would mean touching every one of those call sites -
    // this reacts to the SAME LevelEditor.AnyApplied signal GlobalTimelineView/EditorService already
    // subscribe to, after the operation itself (and EditorExtensions' TargetScope/TargetCounter
    // assignment) has already run.
    //
    // Deliberately keys off operation.TargetScope (pinned once at the operation's own first Execute
    // - see LevelEditorOperation.TargetScope's doc comment), NOT GameData.ActivePrefabId: an Undo/
    // Redo of a Prefab-Mode edit must still resync the RIGHT prefab even after the author has since
    // exited Prefab Mode, at which point ActivePrefabId would already be back to null.
    public class PrefabResyncService : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _editor;
        private readonly PrefabMaterializer _prefabMaterializer;

        private readonly CompositeDisposable _disposables = new(1);

        public PrefabResyncService(GameData gameData, LevelEditor editor, PrefabMaterializer prefabMaterializer)
        {
            _gameData = gameData;
            _editor = editor;
            _prefabMaterializer = prefabMaterializer;
        }

        public void Initialize()
        {
            _editor.AnyApplied.Subscribe(OnAnyApplied).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        private void OnAnyApplied(LevelEditorOperation operation)
        {
            if (operation.TargetScope is not Prefab prefab) return;
            _prefabMaterializer.Resync(prefab.PrefabId, _gameData.Level, ref _gameData.LevelState);
        }
    }
}
