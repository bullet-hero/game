using System;
using BH.GameEditor.Services;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // Mirrors Level.Settings into LevelMeta.LevelDuration on EVERY operation (BufferUpdated, the whole
    // buffer: remaps, undo, generators and history jumps change it too). Dirties nothing: metadata.json is
    // written by the Save that writes level.json.

    /// <summary> Keeps the open level's metadata length in step with Level.Settings, edit by edit. </summary>
    public class LevelDurationSyncService : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly OperationBuffer _operationBuffer;
        private readonly EditorService _editorService;

        private readonly CompositeDisposable _disposables = new(2);

        public LevelDurationSyncService(GameData gameData, OperationBuffer operationBuffer,
            EditorService editorService)
        {
            _gameData = gameData;
            _operationBuffer = operationBuffer;
            _editorService = editorService;
        }

        public void Initialize()
        {
            _operationBuffer.BufferUpdated.Subscribe(_ => Sync()).AddTo(_disposables);

            // A level that arrives already carrying a length of its own - imported, generated, or
            // written by another tool - has nothing in the buffer to trigger on, and a level whose
            // metadata predates the field has 0 there. One sync at open settles both.
            _editorService.LevelOpened.Subscribe(_ => Sync()).AddTo(_disposables);
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }

        private void Sync()
        {
            if (!_gameData.ValidLevel) return;
            if (!_gameData.MetaInfo.IsValid()) return;

            var settings = _gameData.Level.Settings;
            EditorService.DenormaliseDuration(_gameData.MetaInfo.Meta, settings.FrameDuration, settings.Fps);
        }
    }
}
