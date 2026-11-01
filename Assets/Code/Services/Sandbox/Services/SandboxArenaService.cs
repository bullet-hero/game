using System;
using System.IO;
using System.Threading;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Arena;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Sandbox.Services
{
    // The menu's arena with the player in charge (built as BackgroundBotService builds it); the panel,
    // the tutorial or the Auto director decide what fires. Time scale slows hazards, never the avatar.
    // Death, pause (Exit, not Resume) and lives (zero is Immortality): Services/Sandbox/AGENTS.md

    /// <summary> The sandbox's arena: its level, its hazards, and the knobs the side panel turns. </summary>
    public class SandboxArenaService : IStartable, ITickable, IDisposable
    {
        /// <summary> The lives a sandbox opens with - enough to feel a hit, refilled on death. </summary>
        public const int DefaultLives = 3;

        private const int Framerate = 60;

        /// <summary> Seconds the slowdown before a respawn takes, and the speed-up after it - the
        /// same as a run's. </summary>
        public const float RampSeconds = 0.5f;

        private readonly ArenaSettings _settings;
        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly GameCycleService _gameCycle;
        private readonly SandboxAvatarService _avatar;

        private readonly ArenaHazardField _field;
        private readonly IArenaAttack[] _attacks;
        private ArenaAttackDirector _director;
        private Unity.Mathematics.Random _random;

        private readonly CompositeDisposable _disposables = new();
        private CheckpointRamp _ramp;
        private readonly PacedSpawner _paced;
        private float _rampModifier = 1f;
        private CancellationTokenSource _cancellation;
        private LevelMeta _ownMeta;
        private bool _disposed;

        public SandboxArenaService(ArenaSettings settings, GameData gameData, PlayerService playerService,
            LevelPlayer player, LevelStateBuilder builder, InframeObjectIdPool idPool,
            GameCycleService gameCycle, SandboxAvatarService avatar)
        {
            _settings = settings;
            _gameData = gameData;
            _playerService = playerService;
            _player = player;
            _gameCycle = gameCycle;
            _avatar = avatar;

            _field = new ArenaHazardField(settings, gameData, builder, idPool);
            _paced = new PacedSpawner(_field);
            _attacks = ArenaAttacks.Create(settings);

            var seed = unchecked((uint)UnityEngine.Random.Range(int.MinValue, int.MaxValue));
            _random = new Unity.Mathematics.Random(seed == 0u ? 1u : seed);
            WaveGapSeconds = settings.waveGapSeconds;
            RebuildDirector();
        }

        /// <summary> Whether the level is up and hazards may be fired. </summary>
        public bool IsRunning { get; private set; }

        /// <summary> Hazards alive right now. </summary>
        public int HazardsAlive => _field.Live;

        /// <summary> Whether the director fires waves on its own, like the menu's background. </summary>
        public bool Auto { get; set; }

        /// <summary> How fast hazards move and waves come, 1 being the menu's pace. </summary>
        public float TimeScale { get; set; } = 1f;

        /// <summary> Seconds between two waves while <see cref="Auto"/> is on. </summary>
        public float WaveGapSeconds { get; private set; }

        /// <summary> Lives the run has; zero is Immortality. </summary>
        public int Lives => _gameData.PlayerInfo.LifeCount;

        /// <summary> Whether the arena is paused - everything on it stopped. </summary>
        public bool Paused { get; private set; }

        /// <summary> Stops or restarts everything on the arena, as a run's pause does. </summary>
        public void SetPaused(bool paused)
        {
            if (Paused == paused) return;
            Paused = paused;

            if (paused) _playerService.Pause();
            else _playerService.Exit();
        }

        public void Start()
        {
            _gameCycle.GameDeath.Subscribe(_ => _ramp.BeginSlowdown(1f)).AddTo(_disposables);

            _cancellation = new CancellationTokenSource();
            ActivateAsync(_cancellation.Token).Forget();
        }

        public void Tick()
        {
            if (!IsRunning || !_gameData.LevelState.Initialized) return;

            if (!Paused) StepRamp();

            var deltaTime = _gameData.PlayerTime.DeltaTime * math.max(TimeScale, 0f) * _rampModifier;
            _field.Tick(deltaTime);

            if (Auto && _director.Advance(deltaTime, _field.Live, out var attackIndex))
                Fire((ArenaAttackKind)attackIndex);
        }

        /// <summary> Whether a death is being played out right now. </summary>
        public bool IsRespawning => _ramp.IsRunning;

        private void StepRamp()
        {
            if (!_ramp.Step(Time.deltaTime, RampSeconds, out var modifier, out var respawn)) return;

            _rampModifier = _ramp.IsRunning ? modifier : 1f;
            if (!respawn) return;

            Clear();
            _gameCycle.Start();
            _gameCycle.BlockDamage(RampSeconds);
            _avatar.Respawn();
        }

        /// <summary> Fires one wave of <paramref name="kind"/>, moving at <paramref name="pace"/> times its
        /// own speed. False when the arena has no room for the whole wave - a half-emitted wave is the
        /// one shape a thinned wave is not. </summary>
        public bool Fire(ArenaAttackKind kind, float pace = 1f)
        {
            if (!IsRunning) return false;

            var attack = _attacks[(int)kind];
            if (attack.MaxHazardsPerWave > _field.FreeCount) return false;

            // Everything an attack reads is an offset from the CAMERA's centre, because that is the
            // frame its hazards live in - they are parented to ObjectId.Camera.
            var camera = _player.LevelFrameState.FrameInstances.CameraTransform;
            var avatar = _avatar.AvatarPosition - camera.position;

            var context = new ArenaAttackContext(camera, avatar, _field.FreeCount, NextSeed());
            if (math.abs(pace - 1f) < 1e-4f || pace <= 0f)
            {
                attack.Emit(_field, context);
                return true;
            }

            _paced.Pace = pace;
            attack.Emit(_paced, context);
            return true;
        }

        /// <summary> Removes every hazard. </summary>
        public void Clear() => _field.DespawnAll();

        /// <summary> Changes the pause between automatic waves. </summary>
        public void SetWaveGap(float seconds)
        {
            WaveGapSeconds = math.max(0.1f, seconds);
            RebuildDirector();
        }

        /// <summary> Re-issues the run with <paramref name="lives"/> and refills them. </summary>
        public void SetLives(int lives)
        {
            _gameData.SetPlayerInfo(PlayerInfo(math.max(0, lives)));
            _gameCycle.Start();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            IsRunning = false;
            SetPaused(false);
            _cancellation?.Cancel();
            _cancellation?.Dispose();
            _cancellation = null;
            _disposables.Dispose();

            // Hazards go before the level does: they are inframe objects IN that level's state, and
            // DisposeLevel does not know about them.
            _field.Enabled = false;
            _field.DespawnAll();
            _field.Dispose();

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
                _gameData.SetPlayerInfo(PlayerInfo(DefaultLives));

                await _playerService.InitLevel(token);
                if (token.IsCancellationRequested) return;

                // AFTER InitLevel: EnsureCapacity measures the level being loaded, and the arena's
                // hazards are not in it - see BackgroundBotService for what skipping it costs.
                _player.EnsureCapacity(new FrameCapacities(
                    FrameIndex.Reserved + _settings.maxHazards, 0, _settings.maxHazards, 0, 0, 0));

                _gameCycle.Start();

                _field.Ensure();
                _field.Enabled = true;
                IsRunning = true;
            }
            catch (OperationCanceledException)
            {
                // Ordinary: the player left the sandbox mid-load.
            }
            catch (Exception exception)
            {
                BHLogger.LogError($"Sandbox arena failed to start: {exception}");
            }
        }

        private static LevelPlayerInfo PlayerInfo(int lives) => new(
            useCheckpoints: false,
            bot: BotKind.None,
            lifeCount: lives,
            speed: 1f,
            seed: LevelRules.NullSeed,
            launchSource: LaunchSource.Sandbox);

        private static Level BuildEmptyLevel()
        {
            var level = new Level();
            level.Settings.Fps = Framerate;
            level.Settings.FrameDuration = FrameRules.MaxFrameDuration;
            return level;
        }

        // The directory is never read - the level carries no resources - but LevelMetaInfo is only
        // valid with one, and PlayerService.InitLevel asserts validity before anything else.
        private void ClaimMeta()
        {
            if (_gameData.MetaInfo.IsValid()) return;

            _ownMeta = new LevelMeta();
            _gameData.SetMeta(new LevelMetaInfo(new DirectoryInfo(Application.temporaryCachePath), _ownMeta));
        }

        private void RebuildDirector()
        {
            _director = new ArenaAttackDirector(NextSeed(), _settings.maxConcurrentHazards, WaveGapSeconds,
                ArenaAttacks.Count);
        }

        private uint NextSeed()
        {
            var seed = _random.NextUInt();
            return seed == 0u ? 1u : seed;
        }

        // A wave at another pace without an attack knowing: scale the velocities and stretch the life by
        // the same factor and the path is the same, drawn slower. Only the tutorial asks for it.
        private sealed class PacedSpawner : IHazardSpawner
        {
            private readonly IHazardSpawner _inner;

            public PacedSpawner(IHazardSpawner inner) => _inner = inner;

            public float Pace { get; set; } = 1f;

            public bool TrySpawn(ShapeId shapeId, ShapeId colliderId, in RectTransform2D transform,
                float4 color, in ArenaHazard hazard)
            {
                var paced = hazard;
                paced.Velocity *= Pace;
                paced.AngularVelocity *= Pace;
                paced.Life /= Pace;
                return _inner.TrySpawn(shapeId, colliderId, transform, color, paced);
            }
        }
    }
}
