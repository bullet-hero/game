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

        // A REQUEST, NOT A WRITE, and the deferral is what makes a Camera-space checkpoint resolve
        // correctly: the respawn is asked for while the playhead still sits where the player died,
        // and the camera it has to be read against is the one at the checkpoint's own frame. The
        // first OnLevelSimulated after the seek is the earliest moment that camera exists.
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

        // The launch's own choice, and nothing here interprets it: whether that kind has a driver
        // behind it, and whether that driver has anything to say this frame, are BotService's
        // questions. PlayerInfo can legitimately be uninitialized (Game entered directly, with no
        // launch screen behind it), which reads as "nobody chose a bot".

        /// <summary> Which bot this run was launched with. </summary>
        protected override BotKind ActiveBot
            => GameData.PlayerInfo.Initialized ? GameData.PlayerInfo.Bot : BotKind.None;

        public override void Initialize()
        {
            base.Initialize();

            _gameCycleService.GameDamage.Subscribe(_controller.Damage).AddTo(Disposables);

            // A DEATH IS THE ONE THING Reset CANNOT EXPRESS, so it is wired here beside the hit: the
            // avatar has to LEAVE, and every route back into a run already goes through Reset, which
            // makes it arrive. Which route the run then takes is CheckpointService's decision and
            // none of this service's business - the rewind reaches Reset through ApplyRespawn and
            // the result window reaches it through the next LevelStarted.
            //
            // ON THE STOPPING ROUTE THE DEPARTURE IS NOT SEEN, and that is the honest boundary of
            // this feature rather than an oversight: UserSettings.Interface.OpenMenuOnLose ON stops
            // playback on the same frame, LevelStopped destroys the avatar outright, and there is no
            // clock left to play anything on. Making that route animate means the avatar's removal
            // itself has to become asynchronous, which is Docs/Plans/MULTIPLAYER_PLAN.md's subject.
            _gameCycleService.GameDeath.Subscribe(_ => _controller.Despawn()).AddTo(Disposables);
        }

        protected override void OnLevelStarted()
        {
            _controller.Reset(true);
            CreateAvatarWithRun();
        }

        // THE FIRST FRAME A NEW AVATAR IS DRAWN ON IS THIS ONE, not the first simulated frame.
        // AvatarData.Add seeds the inframe objects from the settings' INIT data - a pose at the
        // origin - and the run data only reaches them in OnLevelSimulated, so anything that
        // rendered in between showed that pose and then snapped into place. Pushing here closes
        // the gap; AvatarController.Spawn zeroing the scale is the other half, and together they
        // make that first frame correct AND invisible.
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

        // THE TEARDOWN PATH TAKES THIS ONE AND MAY NOT WAIT. A departure landing is what normally
        // removes the avatar, but a level being disposed cannot wait 0.2 s for one - the frame that
        // stops playback is the frame LevelState's native collections go away, and an unfinished
        // ramp would write into freed memory. So the animation is a nicety on every path that has a
        // future and is skipped outright on the one that does not.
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
            // ABOVE THE HasAvatar GUARD, and that is the whole of what deferred removal cost here: a
            // death now really removes the avatar once its departure lands, so by the time the
            // checkpoint rewind asks for a respawn there is nothing left to move - the respawn is
            // what brings it back. Left below the guard, a run would die once and never return.
            if (_respawnRequested) ApplyRespawn();

            if (!HasAvatar) return;

            DriveAvatar(_controller);

            // THE LAUNCH'S COUNT AND THE SERVICE'S COUNT ARE DIFFERENT QUESTIONS, and the ring needs
            // both: PlayerInfo says how many lives the run was given (which is what decides how many
            // segments the ring has, and stays fixed for the run), GameCycleService says how many
            // are left. Reading the second for both would shrink the ring as it drained.
            _controller.SetLives(GameData.PlayerInfo.Initialized ? GameData.PlayerInfo.LifeCount : 0,
                _gameCycleService.LifeCount);
            _controller.HitboxOpacity = GameData.Settings?.Interface?.HitboxRingOpacity
                                        ?? InterfaceSettings.DefaultHitboxRingOpacity;
            _controller.ShatterEffect = GameData.Settings?.Graphics?.Avatar?.Render ?? true;

            var radius = _controller.RunData.avatarScale * AvatarRules.CollisionScale;
            _controller.RunData.avatarPosition = ClampToCameraView(_controller.RunData.avatarPosition, radius);

            // The clamp above keeps the REAL radius - an i-framed avatar is still bounded by the camera.
            // Only the collision query is told the avatar is not there: CircleCollisionData.IsValid
            // requires Radius > 0, so a zero skips the whole pass rather than merely ignoring its result.
            // A no-collision launch is the same zero for the whole run.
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

            // AFTER the frame it left on, so the last thing drawn is an avatar at nothing rather
            // than the frame before that. This is the local half of Docs/Plans/MULTIPLAYER_PLAN.md's
            // asynchronous removal: the request is AvatarController.Despawn, the ramp is the delay,
            // and this line is the removal actually happening.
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