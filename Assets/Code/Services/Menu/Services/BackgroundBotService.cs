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
using BH.Services.Menu.Models;
using BH.Services.Menu.Services.Attacks;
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
    public class BackgroundBotService : IMenuBackground, IHazardSpawner, IDisposable
    {
        private readonly Settings _settings;
        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _inframeObjectIdPool;
        private readonly GameCycleService _gameCycleService;
        private readonly MenuAvatarService _avatarService;

        private readonly IMenuAttack[] _attacks;
        private readonly MenuAttackDirector _director;

        private NativeArray<ObjectId> _ids;
        private NativeArray<RectTransform2D> _transforms;
        private NativeArray<MenuHazard> _hazards;
        private Stack<int> _free;
        private int _live;

        private CancellationTokenSource _cancellation;
        private LevelMeta _ownMeta;
        private bool _active;
        private bool _disposed;

        public BackgroundBotService(Settings settings, GameData gameData, PlayerService playerService,
            LevelPlayer player, LevelStateBuilder builder, InframeObjectIdPool inframeObjectIdPool,
            GameCycleService gameCycleService, MenuAvatarService avatarService)
        {
            _settings = settings;
            _gameData = gameData;
            _playerService = playerService;
            _player = player;
            _builder = builder;
            _inframeObjectIdPool = inframeObjectIdPool;
            _gameCycleService = gameCycleService;
            _avatarService = avatarService;

            // The tuning is shared by every preset, so a preset is placement math and nothing else -
            // see MenuAttackTuning. Building the table here rather than registering five services
            // keeps "which attacks exist" one readable list instead of a scattered set of bindings.
            var color = settings.hazardColor;
            var tuning = new MenuAttackTuning(settings.hazardSize, settings.minGap,
                new float4(color.r, color.g, color.b, color.a));

            _attacks = new IMenuAttack[]
            {
                new VolleyAttack(tuning, settings.volleyCount, settings.volleySpeed),
                new RainAttack(tuning, settings.rainCount, settings.rainSpeed, settings.rainSpeedJitter),
                new AimedAttack(tuning, settings.aimedCount, settings.aimedSpeed),
                new BloomAttack(tuning, settings.bloomRadiusFraction, settings.bloomClearance,
                    settings.bloomRimSpeed),
                new SweepAttack(tuning, settings.sweepThicknessScale, settings.sweepTurnsPerLife,
                    settings.sweepLifeSeconds, settings.sweepLengthScale),
                new ClosingRingAttack(tuning, settings.closingRingRimSpeed,
                    settings.closingRingOvershoot),
            };

            // Seeded off the clock rather than addressed like level content: the arena is decoration,
            // and a menu that plays the identical wave order on every launch reads as a loop.
            var seed = unchecked((uint)UnityEngine.Random.Range(int.MinValue, int.MaxValue));
            _director = new MenuAttackDirector(seed, settings.maxConcurrentHazards,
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
            // DisposeLevel does not know about them. Returning their ids here is also what keeps the
            // pool honest across a switch away and back.
            DespawnAll();

            _playerService.DisposeLevel();
            _gameData.ClearLevel();

            if (ReferenceEquals(_gameData.MetaInfo.Meta, _ownMeta)) _gameData.ClearMeta();
            _ownMeta = null;
        }

        public void Tick()
        {
            if (!IsRunning || !_gameData.LevelState.Initialized) return;

            MoveHazards();
            SweepDeadHazards();
            EmitWave();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Deactivate();

            // The buffers outlive every activation and are released exactly once - "allocate lazily,
            // keep for the session", the same rule every native buffer in this project follows.
            if (_ids.IsCreated) _ids.Dispose();
            if (_transforms.IsCreated) _transforms.Dispose();
            if (_hazards.IsCreated) _hazards.Dispose();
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
                EnsurePool();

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

        // The pool, allocated on the first activation and kept until the scope goes. A free list
        // rather than a scan, because the sweep below already walks every slot once a frame and the
        // spawn path must not walk it a second time.
        private void EnsurePool()
        {
            if (_ids.IsCreated) return;

            var capacity = math.max(1, _settings.maxHazards);
            _ids = new NativeArray<ObjectId>(capacity, Allocator.Persistent);
            _transforms = new NativeArray<RectTransform2D>(capacity, Allocator.Persistent);
            _hazards = new NativeArray<MenuHazard>(capacity, Allocator.Persistent);

            _free = new Stack<int>(capacity);
            for (var i = capacity - 1; i >= 0; i--) _free.Push(i);
        }

        /// <summary> <see cref="IHazardSpawner"/>. Called by an attack, never by anything else. </summary>
        public bool TrySpawn(ShapeId shapeId, ShapeId colliderId, in RectTransform2D transform,
            float4 color, in MenuHazard hazard)
        {
            if (!IsRunning || _free.Count == 0) return false;

            var slot = _free.Pop();
            var id = _inframeObjectIdPool.Get();

            // The entry carries the FULL-STRENGTH colour and the fade length; what is drawn is that
            // colour with the fade applied, computed here for the birth frame and by the job for
            // every frame after it. Filling both in one place is what keeps a preset to placement
            // math - none of them mentions the fade at all.
            var entry = hazard;
            entry.Color = color;
            entry.FadeSeconds = _settings.fadeSeconds;

            var spawnColor = color;
            spawnColor.w *= MoveJob.Fade(entry.Age, entry.Life, entry.FadeSeconds);

            // Parented to the camera, exactly like the shapes background: a hazard then letterboxes
            // and scales with the arena instead of drifting off whatever the screen happens to be.
            // The ColliderId is what makes it a hazard rather than decoration - an inframe object with
            // ShapeId.Null there is what every overlay in the project passes.
            _builder.AddInframeShape(id, ObjectId.Camera, true, shapeId, colliderId, transform,
                spawnColor, ref _gameData.LevelState);

            _ids[slot] = id;
            _transforms[slot] = transform;
            _hazards[slot] = entry;
            _live++;
            return true;
        }

        private void MoveHazards()
        {
            var job = new MoveJob
            {
                DeltaTime = _gameData.PlayerTime.DeltaTime,
                Ids = _ids,
                Hazards = _hazards,
                Transforms = _transforms,
                RectInstances = _gameData.LevelState.Instances,
                ShapeInstances = _gameData.LevelState.ShapeInstances,
            };
            job.Schedule(_ids.Length, constants.jobInnerBatchCount).Complete();
        }

        // Despawning is structural - it writes into LevelState and returns a pooled id - so it stays
        // on the main thread and out of the job, which only ages what it moves.
        private void SweepDeadHazards()
        {
            for (var i = 0; i < _hazards.Length; i++)
            {
                var hazard = _hazards[i];
                if (!hazard.Alive || hazard.Age < hazard.Life) continue;

                Despawn(i);
            }
        }

        private void DespawnAll()
        {
            if (!_hazards.IsCreated) return;

            for (var i = 0; i < _hazards.Length; i++)
                if (_hazards[i].Alive)
                    Despawn(i);
        }

        private void Despawn(int slot)
        {
            var hazard = _hazards[slot];
            hazard.Alive = false;
            _hazards[slot] = hazard;

            if (_gameData.LevelState.Initialized)
                _builder.RemoveInframeShape(_ids[slot], ref _gameData.LevelState);

            _inframeObjectIdPool.Return(_ids[slot]);
            _ids[slot] = ObjectId.Null;
            _free.Push(slot);
            _live--;
        }

        // A WAVE IS COUNTED IN HAZARDS, NOT IN OBJECTS SPAWNED. The director's cap is what keeps the
        // field open (see its header); asking it for an attack the pool cannot hold would let a
        // half-emitted wave through, which is the one shape a thinned wave is not.
        private void EmitWave()
        {
            if (!_director.Advance(_gameData.PlayerTime.DeltaTime, _live, out var attackIndex)) return;

            var attack = _attacks[attackIndex];
            if (attack.MaxHazardsPerWave > _free.Count) return;

            // Everything an attack reads is expressed as an offset from the CAMERA's centre, because
            // that is the frame its hazards live in - they are parented to ObjectId.Camera. The
            // avatar's own position is a world one, so it is converted here rather than in five
            // presets.
            var camera = _player.LevelFrameState.FrameInstances.CameraTransform;
            var avatar = _avatarService.AvatarPosition - camera.position;

            var context = new MenuAttackContext(camera, avatar, _free.Count, _director.NextSeed());
            attack.Emit(this, context);
        }

        #endregion

#if BH_USE_BURST
        [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast,
            OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
        private struct MoveJob : IJobParallelFor
        {
            [ReadOnly] public float DeltaTime;
            [ReadOnly] public NativeArray<ObjectId> Ids;

            public NativeArray<MenuHazard> Hazards;
            public NativeArray<RectTransform2D> Transforms;

            [NativeDisableParallelForRestriction] public RectInstancesGroup RectInstances;
            [NativeDisableParallelForRestriction] public ShapeInstancesGroup ShapeInstances;

            public void Execute(int index)
            {
                var hazard = Hazards[index];
                if (!hazard.Alive) return;

                hazard.Age += DeltaTime;

                var transform = Transforms[index];
                transform.position += hazard.Velocity * DeltaTime;
                transform.rotation += hazard.AngularVelocity * DeltaTime;

                // Saturated rather than wrapped: a finished ramp is a hazard at its final size, which
                // is what lets a growing ring hold its size for the rest of its life instead of
                // snapping back to a point.
                var t = hazard.Life > 0f ? math.saturate(hazard.Age / hazard.Life) : 1f;
                transform.size = math.lerp(hazard.SizeStart, hazard.SizeEnd, t);

                var id = Ids[index];
                RectInstances.SetInframe(id, transform);

                // THE FADE IS COSMETIC AND THE HITBOX IS NOT. Only the alpha moves - a hazard is
                // lethal from the frame it is spawned to the frame it is despawned, including both
                // fades, because a collider that appeared a tenth of a second before it could be seen
                // would be exactly the unfair moment the whole arena is tuned against. It is short
                // enough that this is a look rather than a warning.
                var colour = hazard.Color;
                colour.w *= Fade(hazard.Age, hazard.Life, hazard.FadeSeconds);
                ShapeInstances.SetInframeColor(id, colour);

                Transforms[index] = transform;
                Hazards[index] = hazard;
            }

            /// <summary> 0 at birth and at death, 1 in between. Shared with the spawn path, so the
            /// frame a hazard is created on is already faded rather than flashing at full strength. </summary>
            internal static float Fade(float age, float life, float fade)
            {
                if (fade <= 0f) return 1f;

                var rising = math.saturate(age / fade);
                var falling = life > 0f ? math.saturate((life - age) / fade) : 1f;
                return math.min(rising, falling);
            }
        }

        private const int Framerate = 60;

        [Serializable]
        public class Settings
        {
            // The ceiling the whole arena is sized from, and the one number that has to be a hard cap
            // rather than a tendency: the menu's bot is REACTIVE (its hazards are inframe, so it can
            // see no future - see ReflexProfile.MenuArena), and a reactive dodger cannot thread a gap
            // that needs timing. A moment where every route is covered is not a hard moment, it is an
            // unfair one.
            public int maxHazards = 128;

            /// <summary> Hazards that may be in the air at once. Bounded by the pool, not by it. </summary>
            public int maxConcurrentHazards = 24;

            // Waves overlap by life/gap, so this is what decides how many patterns are on screen at
            // once rather than any cap: at 1.3s against lives of two to five seconds, three or four
            // are in the air together. maxConcurrentHazards is only the ceiling that stops a run of
            // wide waves from filling the arena.

            /// <summary> Seconds between one wave and the next. </summary>
            public float waveGapSeconds = 1.3f;

            /// <summary> Side of an ordinary hazard, in world units. </summary>
            public float hazardSize = 1f;

            /// <summary> Smallest gap left between two hazards of one wave, in world units. A wave is
            /// thinned until it fits, so on a 17.8-wide arena this is about five lanes. </summary>
            public float minGap = 2.5f;

            // SPEEDS ARE ABSOLUTE, IN WORLD UNITS PER SECOND, and they differ per preset because the
            // ESCAPE differs. The arena is 17.8 x 10 and the avatar walks at 10 a second:
            //
            //   - a volley and rain are left SIDEWAYS, so they may cross faster than the avatar walks
            //     and still be trivially fair - stepping out of a line costs one avatar width;
            //   - an aimed shot is a race against the shot itself, and it is the one preset that
            //     chases, so it stays well under walking pace;
            //   - both rings are races against a rim, so they are the slowest things in the arena.
            //
            // One shared duration could express none of this, which is how the aimed shot previously
            // ended up travelling as fast as the volley.

            /// <summary> Fastest thing here, and deliberately above walking pace. </summary>
            public float volleySpeed = 13f;

            public float rainSpeed = 8f;

            /// <summary> Spread of rain speeds either side of <see cref="rainSpeed"/>, as a fraction.
            /// This is the stagger: a slower drop simply arrives later. </summary>
            public float rainSpeedJitter = 0.3f;

            /// <summary> The only preset that aims, so the slowest of the travelling ones. </summary>
            public float aimedSpeed = 5f;

            public int volleyCount = 6;
            public int rainCount = 7;
            public int aimedCount = 3;

            /// <summary> A bloom's final diameter, as a fraction of the arena's shorter half-extent. </summary>
            public float bloomRadiusFraction = 0.55f;

            /// <summary> How far from the avatar a bloom must be centred, in world units. Kept under
            /// the arena's own half-height (5), or the placement search fails every time and the
            /// preset silently never fires. </summary>
            public float bloomClearance = 4f;

            /// <summary> How fast a bloom's rim travels outward. A race against a rim, so it is one of
            /// the slow ones. </summary>
            public float bloomRimSpeed = 3.5f;

            // The one attack with no walking answer - see ClosingRingAttack. Deliberately the slowest
            // rim in the arena: the trap is that the ring outgrows the ARENA, not that it outruns the
            // avatar, and a faster rim would only take away the seconds a bot that decides late needs
            // to see it coming.

            /// <summary> How fast the closing ring's rim travels outward. </summary>
            public float closingRingRimSpeed = 3f;

            /// <summary> How far past the arena's far corner the ring grows. Above 1 by definition -
            /// it has to leave no outside to stand in. </summary>
            public float closingRingOvershoot = 1.25f;

            /// <summary> How long a hazard takes to fade in, and to fade out again before it dies.
            /// Cosmetic only - the hitbox is live for the whole lifetime, fades included. </summary>
            public float fadeSeconds = 0.1f;

            public float sweepThicknessScale = 0.7f;

            /// <summary> A sweep's length as a multiple of the arena's half-diagonal. Above 2 it
            /// reaches past the far edge from wherever it is hinged, which is what makes it a bar
            /// across the whole screen rather than a spoke in one corner. </summary>
            public float sweepLengthScale = 3.6f;

            /// <summary> Full turns a sweep makes over its life. One means it comes all the way back
            /// round. </summary>
            public float sweepTurnsPerLife = 1f;

            /// <summary> How long a sweep stays up. With turnsPerLife this is its angular speed. </summary>
            public float sweepLifeSeconds = 5f;

            public Color hazardColor = new(1f, 0.35f, 0.45f, 0.85f);
        }
    }
}