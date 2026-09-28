using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Shared.Arena;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Logging;
using BH.SDK.Transforms;
using Cysharp.Threading.Tasks;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Menu.Services
{
    // THE ARENA IS AN INFRAME LEVEL PLAYED FOR REAL. Its hazards are inframe objects carrying a real
    // ColliderId, emitted while the player watches; nothing about them is authored and no file is
    // read. What it does need is a LEVEL, and only for the AVATAR: PlayerService.AllowInput (without
    // which BaseAvatarService never even asks the bot for a frame), the LevelSimulated event that
    // drives it, an advancing clock, and LevelStateBuilder.AddLevel - which is what registers every
    // shape preset's TRIANGLES into LevelState.CompositeShapes and therefore what makes a preset
    // ShapeId usable as a hitbox at all. All four come from _data.levelInitialized, and InitLevel is
    // the only thing that sets it. So the level is empty and exists to be a clock and a stage.
    //
    // NO LOOP RANGE, on purpose: a wrap moves the playhead backwards, and a monotonic clock at 60 fps
    // takes hours to reach MaxFrameDuration, which no menu session lasts.
    //
    // GameData IS how a level crosses from one scope to the next, and LevelView.Close already records
    // what forgetting that costs - a ClearMeta on the way out left GameEntryPoint with a null
    // LevelDirectory. So this claims the meta only when nothing else holds one, and gives it back
    // only when the live one is still the one it set.

    /// <summary>
    /// The menu's live arena: an empty level, a bot-driven avatar, and hazards emitted in real time.
    /// </summary>
    public class BackgroundBotService : IMenuBackground, IDisposable
    {
        private readonly ArenaSettings _settings;
        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly GameCycleService _gameCycleService;
        private readonly MenuAvatarService _avatarService;

        private readonly IArenaAttack[] _attacks;
        private readonly ArenaAttackDirector _director;
        private readonly ArenaHazardField _field;

        private CancellationTokenSource _cancellation;
        private LevelMeta _ownMeta;
        private bool _active;
        private bool _disposed;

        public BackgroundBotService(ArenaSettings settings, GameData gameData, PlayerService playerService,
            LevelPlayer player, LevelStateBuilder builder, InframeObjectIdPool inframeObjectIdPool,
            GameCycleService gameCycleService, MenuAvatarService avatarService)
        {
            _settings = settings;
            _gameData = gameData;
            _playerService = playerService;
            _player = player;
            _gameCycleService = gameCycleService;
            _avatarService = avatarService;

            _field = new ArenaHazardField(settings, gameData, builder, inframeObjectIdPool);
            _attacks = ArenaAttacks.Create(settings);

            // Seeded off the clock rather than addressed like level content: the arena is decoration,
            // and a menu that plays the identical wave order on every launch reads as a loop.
            var seed = unchecked((uint)UnityEngine.Random.Range(int.MinValue, int.MaxValue));
            _director = new ArenaAttackDirector(seed, settings.maxConcurrentHazards,
                settings.waveGapSeconds, _attacks.Length);
        }

        /// <summary> Whether the arena's level is up and running. False for the whole of the load. </summary>
        public bool IsRunning { get; private set; }

        public void Activate()
        {
            if (_active || _disposed) return;
            _active = true;

            _cancellation = new CancellationTokenSource();
            ActivateAsync(_cancellation.Token).Forget();
        }

        public void Deactivate()
        {
            if (!_active) return;
            _active = false;
            IsRunning = false;

            // Cancelled BEFORE the teardown, so a load still in flight cannot write into GameData
            // after this method has already cleared it.
            _cancellation?.Cancel();
            _cancellation?.Dispose();
            _cancellation = null;

            // Hazards go before the level does: they are inframe objects IN that level's state, and
            // DisposeLevel does not know about them.
            _field.Enabled = false;
            _field.DespawnAll();

            _playerService.DisposeLevel();
            _gameData.ClearLevel();

            if (ReferenceEquals(_gameData.MetaInfo.Meta, _ownMeta)) _gameData.ClearMeta();
            _ownMeta = null;
        }

        public void Tick()
        {
            if (!IsRunning || !_gameData.LevelState.Initialized) return;

            _field.Tick(_gameData.PlayerTime.DeltaTime);
            EmitWave();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Deactivate();

            // The buffers outlive every activation and are released exactly once.
            _field.Dispose();
        }

        private async UniTaskVoid ActivateAsync(CancellationToken token)
        {
            try
            {
                _gameData.SetLevel(BuildEmptyLevel());
                ClaimMeta();
                _gameData.SetPlayerInfo(ArenaPlayerInfo);

                await _playerService.InitLevel(token);
                if (token.IsCancellationRequested || !_active) return;

                // AFTER InitLevel, never before: EnsureLevelCapacity measures the level being loaded,
                // and the arena's own hazards are not in it. Without this the pools discover the
                // arena one frame after it exists, which costs a reallocation plus a "grown
                // mid-playback" warning on every entry into the menu - the same call, for the same
                // reason, BackgroundShapesService already makes.
                _player.EnsureCapacity(new FrameCapacities(
                    FrameIndex.Reserved + _settings.maxHazards, 0, _settings.maxHazards, 0, 0, 0));

                // Started for the DAMAGE and never for the outcome: nothing in this scope subscribes
                // to GameDeath, and PlayerInfo.LifeCount is 0 (Immortality), so a hit spends its
                // i-frames and its knockback and the arena carries on. That is what makes "a hit is
                // decorative" a fact about the wiring rather than a promise.
                _gameCycleService.Start();

                // Lazily, and only here: a session that never opens the arena - the player left the
                // background on Shapes or None - allocates none of this.
                _field.Ensure();
                _field.Enabled = true;

                IsRunning = true;
            }
            catch (OperationCanceledException)
            {
                // Ordinary: the player left the menu, or switched the background, mid-load.
            }
            catch (Exception exception)
            {
                // Never fatal. A menu that cannot open is a bad way to learn the arena failed, so this
                // reports and leaves the screen with no background rather than propagating.
                BHLogger.LogError($"Menu arena failed to start: {exception}");
                Deactivate();
            }
        }

        // A run nobody launched: no checkpoints to resume into, zero lives (which IS Immortality, so
        // GameCycleService never counts one down), and a LaunchSource of its own - the one thing
        // ReflexBotDriver reads to resolve ReflexProfile.MenuArena.
        private static LevelPlayerInfo ArenaPlayerInfo => new(
            useCheckpoints: false,
            bot: BotKind.Reflex,
            lifeCount: 0,
            speed: 1f,
            seed: LevelRules.NullSeed,
            launchSource: LaunchSource.MenuBackground);

        // Built in code rather than through EmptyLevelGenerator: a generator exists to turn authored
        // parameters into content, and there is nothing here to author.
        private static Level BuildEmptyLevel()
        {
            var level = new Level();
            level.Settings.Fps = Framerate;
            level.Settings.FrameDuration = FrameRules.MaxFrameDuration;
            return level;
        }

        // The directory is never read - the level carries no resources, so LoadUserDefined has
        // nothing to open - but LevelMetaInfo is only valid with one, and PlayerService.InitLevel
        // asserts validity before it does anything else.
        private void ClaimMeta()
        {
            if (_gameData.MetaInfo.IsValid()) return;

            _ownMeta = new LevelMeta();
            _gameData.SetMeta(new LevelMetaInfo(
                new DirectoryInfo(Application.temporaryCachePath), _ownMeta));
        }

        #region Hazards

        // A WAVE IS COUNTED IN HAZARDS, NOT IN OBJECTS SPAWNED. The director's cap is what keeps the
        // field open (see its header); asking it for an attack the pool cannot hold would let a
        // half-emitted wave through, which is the one shape a thinned wave is not.
        private void EmitWave()
        {
            if (!_director.Advance(_gameData.PlayerTime.DeltaTime, _field.Live, out var attackIndex)) return;

            var attack = _attacks[attackIndex];
            if (attack.MaxHazardsPerWave > _field.FreeCount) return;

            // Everything an attack reads is expressed as an offset from the CAMERA's centre, because
            // that is the frame its hazards live in - they are parented to ObjectId.Camera. The
            // avatar's own position is a world one, so it is converted here rather than in five
            // presets.
            var camera = _player.LevelFrameState.FrameInstances.CameraTransform;
            var avatar = _avatarService.AvatarPosition - camera.position;

            var context = new ArenaAttackContext(camera, avatar, _field.FreeCount, _director.NextSeed());
            attack.Emit(_field, context);
        }

        #endregion

        private const int Framerate = 60;
    }
}