using System;
using BH.GameEditor.Services;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // THE LENGTH IS DENORMALISED INTO metadata.json (LevelMeta.LevelDuration, which has its own
    // header saying why the browser cannot measure it itself), and it used to be written at save
    // time ONLY - into the COPY the save serializes, never into the meta this session holds. The
    // file was therefore right and everything reading memory was wrong, silently and for the rest of
    // the session: the editor's own level list re-seeds itself from the open level's in-memory
    // MetaInfo (LevelsCache.Clear(metaInfo)), so shortening a level and saving it left the card
    // showing the old length, and LevelCopyService wrote that stale number into a brand new copy.
    //
    // So the length is mirrored ON EVERY EDIT instead. The signal is OperationBuffer.BufferUpdated,
    // which is the same one LevelDirtyService reads and is deliberately the WHOLE buffer rather than
    // the two length operations: a framerate remap, an undo, a redo, a generator and a history jump
    // all change the answer and none of them is a length edit. The work is one division, so asking
    // on every operation is cheaper than deciding which operations to ask on.
    //
    // It does NOT dirty the level and does not need to: metadata.json is written by the same Save
    // that writes level.json, so a mirror that only ever follows an edit already made cannot be the
    // thing that owes a write.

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
