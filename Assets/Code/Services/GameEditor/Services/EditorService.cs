using System;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.SDK.Services;
using BH.SDK.Utils;
using BH.SDK.Serialization.Serializers;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    public class EditorService : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelLoaderService _levelLoader;
        private readonly PlayData _playData;
        private readonly LevelEditor _editor;
        private readonly OperationBuffer _operationBuffer;
        private readonly PlayerService _playerService;
        private readonly UserLogger _logger;
        private readonly EditorAvatarService _editorAvatar;
        private readonly LevelPlayer _levelPlayer;

        private readonly CompositeDisposable _disposables;

        public EditorService(GameData gameData, LevelLoaderService levelLoader, PlayData playData, LevelEditor editor,
            OperationBuffer operationBuffer, PlayerService playerService, UserLogger logger,
            EditorAvatarService editorAvatar, LevelPlayer levelPlayer)
        {
            _gameData = gameData;
            _levelLoader = levelLoader;
            _playData = playData;
            _editor = editor;
            _operationBuffer = operationBuffer;
            _playerService = playerService;
            _logger = logger;
            _editorAvatar = editorAvatar;
            _levelPlayer = levelPlayer;

            _disposables = new CompositeDisposable(4);
        }

        public void Initialize()
        {
            // Objects are created by hand here, so outgrowing the per-frame buffers is routine
            // rather than an emergency - it only changes how the growth is reported. Reset on the
            // way out, same as EditorAudioMuteService/EditorPostProcessingService do with their flags.
            _levelPlayer.RoutineCapacityGrowth = true;
            _disposables.Add(Disposable.Create(() => _levelPlayer.RoutineCapacityGrowth = false));

            _playerService.LevelTimeSimulated.Subscribe(OnTimeSimulated).AddTo(_disposables);
            _disposables.Add(Disposable.Create(() =>
            {
                _editorAvatar.DestroyIfExists();
                
                if (_gameData.IsEditorRoundTrip)
                {
                    _playerService.ClearFrame();
                    return;
                }
                _playerService.DisposeLevel();
            }));

            _editor.UndoApplied.Subscribe(EditorUpdated).AddTo(_disposables);
            _editor.RedoApplied.Subscribe(EditorUpdated).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }
        
        private void OnTimeSimulated(PlayData playData)
        {
            // TODO add realization for playmode in editor
            
            if (playData.timeLevel > _playerService.SecondsDuration)
            {
                playData.timeLevel = FrameRules.MinTime;
            }
            else if (playData.timeLevel < FrameRules.MinTime)
            {
                playData.timeLevel = FrameRules.MinTime;
                _playerService.Stop();
            }
        }
        private void EditorUpdated(LevelEditorOperation operation)
        {
            _playerService.ForceUpdate();
        }

        public async UniTask LoadLevelAsync(LevelMetaInfo info, CancellationToken token = new())
        {
            if (_playData.levelInitialized)
                DisposeLevel();

            var (level, levelFormat) = await _levelLoader.LoadLevel(info.LevelDirectory, token);

            _gameData.SetMeta(info.WithLevelFormat(levelFormat));
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);

            await _playerService.InitLevel(token);
        }
        public async UniTask CreateLevelAsync(Level level, LevelMeta meta,
            SerializationType levelFormat = SerializationType.Json, SerializationType metaFormat = SerializationType.Json,
            CancellationToken token = new())
        {
            if (_playData.levelInitialized)
                DisposeLevel();

            var newDirectory = PathUtils.GetLevelDirectoryInfo(meta.LevelId);
            var metaInfo = new LevelMetaInfo(newDirectory, meta, levelFormat, metaFormat);

            _gameData.SetMeta(metaInfo);
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);

            await _playerService.InitLevel(token);

            // A CREATED LEVEL IS ON DISK BEFORE THE AUTHOR TOUCHES IT. Until it is, the level folder
            // is whatever the generator left there - for an import that is a song and a cover with no
            // level.* or meta.* beside them, which is exactly the shape the loader reads as an
            // invalid directory, and for a blank preset it is a folder that does not exist at all.
            // So the resources are already committed while the document that references them is not,
            // and anything short of a clean exit through Save (a crash, a scope switch, a close
            // without saving) leaves that half behind for the level browser to trip over.
            //
            // Save runs LAST rather than before InitLevel because it needs the built LevelState: the
            // capacity and font hints it refreshes are read off it, not off the model.
            await Save();
        }

        private void DisposeLevel()
        {
            _operationBuffer.Clear();
            _playerService.DisposeLevel();
        }

        public async UniTask Save()
        {
            if (!_playData.levelInitialized) return;
            
            _gameData.AssertLevel();
            _gameData.AssertMeta();

            // Refresh the advisory per-frame capacity measurement (see LevelHints.Limits). Saving is
            // the only place it's recomputed - it's a whole-level sweep, and a stale hint costs
            // nothing worse than one reallocation at load time. The Auto verdicts come from
            // LevelState rather than being re-derived, so the hint splits the two shape pools the
            // same way the running player does (see PlayerService.EnsureLevelCapacity).
            var shaders = _gameData.LevelState.ShapeInstances.Shaders;
            _gameData.Level.Hints.Limits = LevelCapacityUtils.GetPeakUsage(_gameData.Level,
                shape => shaders.TryGetValue(shape.ObjectId, out var opaque) && opaque);

            // Same deal for the per-font character sets (see LevelHints.FontCharacters): also
            // advisory, also a whole-level sweep, and also pointless to recompute on every keystroke
            // - a set that lags the text by one save costs an unwarmed glyph, nothing more. The
            // gen_font_cache generator is the on-demand rebuild for a level that arrived from
            // elsewhere; this is what keeps the author's own levels current without them asking.
            FontCharacterService.Apply(_gameData.Level.Hints, _gameData.Level.Game);

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            _levelLoader.ValidateLevelDirectory(levelDirectory);
            await _levelLoader.SaveMetaInfo(levelDirectory, _gameData.MetaInfo.Meta, _gameData.MetaInfo.MetaFormat);
            await _levelLoader.SaveLevel(levelDirectory, _gameData.Level, _gameData.MetaInfo.LevelFormat);

            _logger.InfoKey("editor_level_saved");
        }

        // Converting an already-created level to another format is a FILE operation and nothing else:
        // the model in memory is already what has to be written, so there is no reload, no
        // resimulation, no selection or undo-stack reset - only which serializer writes it and the one
        // format field MetaInfo carries for the next ordinary Save. FileLoaderService.SaveEnvelope
        // removes the file the old format left behind, so the pair (directory, base name) still names
        // exactly one file afterwards. Don't "helpfully" reopen the level here for consistency.

        /// <summary> Rewrites level.* in another format and points MetaInfo at it. </summary>
        public async UniTask SaveLevelAs(SerializationType format, CancellationToken token = new())
        {
            if (!_playData.levelInitialized) return;

            _gameData.AssertLevel();
            _gameData.AssertMeta();

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            _levelLoader.ValidateLevelDirectory(levelDirectory);
            await _levelLoader.SaveLevel(levelDirectory, _gameData.Level, format, token);
            _gameData.SetMeta(_gameData.MetaInfo.WithLevelFormat(format));

            _logger.InfoKey("editor_level_file-saved", SerializationModeUtils.GetDisplayName(format));
        }

        /// <summary> Rewrites metadata.* in another format and points MetaInfo at it. </summary>
        public async UniTask SaveMetaAs(SerializationType format, CancellationToken token = new())
        {
            if (!_playData.levelInitialized) return;

            _gameData.AssertMeta();

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            _levelLoader.ValidateLevelDirectory(levelDirectory);
            await _levelLoader.SaveMetaInfo(levelDirectory, _gameData.MetaInfo.Meta, format, token);
            _gameData.SetMeta(_gameData.MetaInfo.WithMetaFormat(format));

            _logger.InfoKey("editor_level_meta-saved", SerializationModeUtils.GetDisplayName(format));
        }

        public async UniTask Delete()
        {
            _gameData.AssertLevel();
            _gameData.AssertMeta();

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            DisposeLevel();
            await _levelLoader.DeleteLevel(levelDirectory);
            
            _logger.InfoKey("editor_level_deleted");
        }
    }
}