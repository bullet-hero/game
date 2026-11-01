using System;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.AvatarHub.Services
{
    // SandboxArenaService without the hazards: an empty level the avatar lives in. Its meta is claimed and
    // released the same way (Services/Sandbox/AGENTS.md).

    /// <summary> The Avatar Hub's arena: an empty level, started once, torn down with the scope. </summary>
    public class AvatarHubArenaService : IStartable, IDisposable
    {
        private const int Framerate = 60;

        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly GameCycleService _gameCycle;

        private CancellationTokenSource _cancellation;
        private LevelMeta _ownMeta;
        private bool _disposed;

        public AvatarHubArenaService(GameData gameData, PlayerService playerService, GameCycleService gameCycle)
        {
            _gameData = gameData;
            _playerService = playerService;
            _gameCycle = gameCycle;
        }

        public void Start()
        {
            _cancellation = new CancellationTokenSource();
            ActivateAsync(_cancellation.Token).Forget();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _cancellation?.Cancel();
            _cancellation?.Dispose();
            _cancellation = null;

            _playerService.DisposeLevel();
            _gameData.ClearLevel();

            if (ReferenceEquals(_gameData.MetaInfo.Meta, _ownMeta)) _gameData.ClearMeta();
            _ownMeta = null;
        }

        private async UniTaskVoid ActivateAsync(CancellationToken token)
        {
            try
            {
                _gameData.SetLevel(BuildEmptyLevel());
                ClaimMeta();
                _gameData.SetPlayerInfo(new LevelPlayerInfo(
                    useCheckpoints: false,
                    bot: BotKind.None,
                    lifeCount: 0,
                    speed: 1f,
                    seed: LevelRules.NullSeed,
                    launchSource: LaunchSource.AvatarHub));

                await _playerService.InitLevel(token);
                if (token.IsCancellationRequested) return;

                _gameCycle.Start();
            }
            catch (OperationCanceledException)
            {
                // Ordinary: the player left the hub mid-load.
            }
            catch (Exception exception)
            {
                BHLogger.LogError($"Avatar Hub arena failed to start: {exception}");
            }
        }

        private static Level BuildEmptyLevel()
        {
            var level = new Level();
            level.Settings.Fps = Framerate;
            level.Settings.FrameDuration = FrameRules.MaxFrameDuration;
            return level;
        }

        // LevelMetaInfo is only valid with a directory, and PlayerService.InitLevel asserts validity first.
        private void ClaimMeta()
        {
            if (_gameData.MetaInfo.IsValid()) return;

            _ownMeta = new LevelMeta();
            _gameData.SetMeta(new LevelMetaInfo(new DirectoryInfo(Application.temporaryCachePath), _ownMeta));
        }
    }
}
