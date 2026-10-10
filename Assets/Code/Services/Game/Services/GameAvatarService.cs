using BH.Core.Utils;
using BH.GamePlayer;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Events;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Bots;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Controls;
using UniRx;
using Unity.Mathematics;
using UnityEngine.InputSystem;

namespace BH.Services.Game.Services
{
    public class GameAvatarService : BaseAvatarService
    {
        private readonly AvatarSettings _settings;
        private readonly GameCycleService _gameCycleService;
        private readonly AvatarController _controller;

        // Exposed for the statistics collector, which reads the two running counters the controller
        // keeps (dashes and distance) and takes the delta across a run. Read-only on purpose: this
        // service owns the controller lifecycle, and nothing outside may drive it.
        public AvatarController Controller => _controller;

        private int _avatarId = -1;
        private bool HasAvatar => _avatarId >= 0;

        // A request, not a write: a Camera-space checkpoint must be read against the camera at its own
        // frame, which exists from the first OnLevelSimulated after the seek.
        private Checkpoint _pendingRespawn;
        private bool _respawnRequested;

        public GameAvatarService(AvatarSettings settings, PlayerService playerService,
            GameData gameData, KeybindingsService keybindings, GameCycleService gameCycleService,
            LevelPlayer player, InframeAvatarService inframeAvatar, ControlService controls,
            BotService bot)
            : base(playerService, gameData, keybindings, player, inframeAvatar, controls, bot)
        {
            _controller = new AvatarController(settings, gameData, player, gameCycleService);
            _settings = settings;
            _gameCycleService = gameCycleService;
        }

        // The launch's own choice; whether that kind has a driver is BotService's question. PlayerInfo can
        // be uninitialized (Game entered directly), which reads as "nobody chose a bot".

        /// <summary> Which bot this run was launched with. </summary>
        protected override BotKind ActiveBot
            => GameData.PlayerInfo.Initialized ? GameData.PlayerInfo.Bot : BotKind.None;

        public override void Initialize()
        {
            base.Initialize();

            _gameCycleService.GameDamage.Subscribe(_controller.Damage).AddTo(Disposables);

            // A death is what Reset cannot express, so it is wired here: the avatar must LEAVE. Which route
            // the run takes is CheckpointService's call. On the stopping route (OpenMenuOnLose) LevelStopped
            // destroys the avatar outright, so its departure is not seen (MULTIPLAYER_PLAN.md).
            _gameCycleService.GameDeath.Subscribe(_ => _controller.Despawn()).AddTo(Disposables);
        }

        protected override void OnLevelStarted()
        {
            _controller.Reset(true);
            CreateAvatarWithRun();
        }

        // The first frame a new avatar is drawn on is this one, not the first simulated frame: the inframe
        // objects are seeded from INIT data, so push the run data here. AvatarController.Spawn zeroes the
        // scale (the other half), making that first frame correct and invisible.
        private void CreateAvatarWithRun()
        {
            _avatarId = InframeAvatar.CreateAvatar();

            var created = InframeAvatar.GetAvatar(_avatarId);
            created.SetRun(_controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, created);
        }


        protected override void OnLevelStopped()
        {
            Player.OverlapDetectionProvider.UpdateOverlap(float2.zero, 0f);
            DestroyAvatarNow();
        }

        // The teardown path cannot wait for a departure landing: the frame that stops playback frees
        // LevelState's native collections, and an unfinished ramp would write into freed memory.
        private void DestroyAvatarNow()
        {
            if (!HasAvatar) return;
            InframeAvatar.DestroyAvatar(_avatarId);
            _avatarId = -1;
        }

        // Null is a legal argument and means the level's own start - a run rewinding with no
        // checkpoint reached behind it, which is what happens before the first one and whenever the
        // launch turned checkpoints off.

        /// <summary> Puts the avatar back at <paramref name="checkpoint"/> on the next simulated
        /// frame, as freshly as a level start would. </summary>
        public void Respawn(Checkpoint checkpoint)
        {
            _pendingRespawn = checkpoint;
            _respawnRequested = true;
        }

        protected override void OnLevelSimulated(bool frameChanged)
        {
            // Above the HasAvatar guard: a death removes the avatar once its departure lands, and the
            // respawn is what brings it back. Below the guard a run would die once and never return.
            if (_respawnRequested) ApplyRespawn();

            if (!HasAvatar) return;

            DriveAvatar(_controller);

            // The launch's count (ring segments, fixed for the run) and the service's count (lives left)
            // are different questions; reading the second for both would shrink the ring as it drained.
            _controller.SetLives(GameData.PlayerInfo.Initialized ? GameData.PlayerInfo.LifeCount : 0,
                _gameCycleService.LifeCount);
            _controller.HitboxOpacity = GameData.Settings?.Interface?.HitboxRingOpacity
                                        ?? InterfaceSettings.DefaultHitboxRingOpacity;
            _controller.ShatterEffect = GameData.Settings?.Graphics?.Avatar?.Render ?? true;

            var radius = _controller.RunData.avatarScale * AvatarRules.CollisionScale;
            _controller.RunData.avatarPosition = ClampToCameraView(_controller.RunData.avatarPosition, radius);

            // The clamp keeps the REAL radius (an i-framed avatar is still bounded by the camera). Only the
            // collision query is told it is not there: Radius > 0 is required, so zero skips the whole pass.
            var untouchable = _controller.InInvulnerability || GameData.PlayerInfo.NoCollision;
            Player.OverlapDetectionProvider.UpdateOverlap(_controller.RunData.avatarPosition,
                untouchable ? 0f : radius);

            // Stored back on purpose - AvatarData is a struct and SetRun writes its own per-frame
            // bookkeeping into it (see InframeAvatarService.GetAvatar).
            var avatarData = InframeAvatar.GetAvatar(_avatarId);
#if DEBUG // useful for debug purposes
            avatarData.SetInitData(_settings.InitData, ref GameData.LevelState);
            avatarData.SetSkin(_settings.FallbackSkin, ref GameData.LevelState);
#endif
            avatarData.SetRun(_controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, avatarData);

            // After the frame it left on, so the last thing drawn is an avatar at nothing. The local half of
            // the asynchronous removal in MULTIPLAYER_PLAN.md: Despawn asks, the ramp delays, this removes.
            if (_controller.IsDespawned) DestroyAvatarNow();
        }

        // ResetSession is the half that is easy to forget and impossible to miss once seen: a
        // cursor left where the player died drags the avatar straight back out of the checkpoint it
        // was just placed in. Dropping it reborns it on the avatar, exactly as a level start does.
        private void ApplyRespawn()
        {
            _respawnRequested = false;

            _controller.Reset(true);
            Controls.ResetSession();

            // Reset has just started the arrival; this is what there is to arrive INTO. A run that
            // died has no avatar left by now - its departure removed it - and one that never did
            // (checkpoints off, a scrub, an editor round trip) still has the one it was using.
            if (!HasAvatar) CreateAvatarWithRun();

            var camera = Player.LevelFrameState.FrameInstances.CameraTransform;
            _controller.RunData.avatarPosition = CheckpointMath.ResolveSpawn(_pendingRespawn,
                camera, GameData.LevelState.Settings.Seed);

            _pendingRespawn = null;
        }
    }
}