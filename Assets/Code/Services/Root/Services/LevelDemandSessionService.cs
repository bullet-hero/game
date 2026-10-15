using System;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;
using BH.Services.Shared.Performance;
using UniRx;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Measured in memory and kept for the session, never written back: a player's level file is theirs, and
    // the editor's own save measures again anyway.

    /// <summary> The demand of every level opened this session: the file's own when this build can read it,
    /// otherwise one measured right after the level was built. </summary>
    public sealed class LevelDemandSessionService : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly LevelDemandAnalyzer _analyzer;

        private readonly CompositeDisposable _disposables = new();
        private readonly Dictionary<LevelId, LevelDemand> _measured = new();

        public LevelDemandSessionService(GameData gameData, PlayerService playerService,
            LevelDemandAnalyzer analyzer)
        {
            _gameData = gameData;
            _playerService = playerService;
            _analyzer = analyzer;
        }

        public void Initialize()
        {
            _playerService.LevelInitialized.Subscribe(_ => MeasureOpenLevel()).AddTo(_disposables);
        }

        /// <summary> The demand to score <paramref name="meta"/> with; null when it is unknown. </summary>
        public LevelDemand Resolve(LevelMeta meta)
        {
            if (meta == null) return null;
            if (LevelDemand.IsCurrent(meta.LevelDemand)) return meta.LevelDemand;
            return _measured.TryGetValue(meta.LevelId, out var demand) ? demand : null;
        }

        public void Dispose() => _disposables.Dispose();

        private void MeasureOpenLevel()
        {
            var meta = _gameData.MetaInfo.Meta;
            if (meta == null || _gameData.Level == null || LevelDemand.IsCurrent(meta.LevelDemand)) return;

            var demand = _analyzer.Analyze(_gameData.Level, ref _gameData.LevelState, _gameData.PlayerTime);
            if (demand != null) _measured[meta.LevelId] = demand;
        }
    }
}
