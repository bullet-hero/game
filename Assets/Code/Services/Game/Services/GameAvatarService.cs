using BH.Core.Utils;
using BH.GamePlayer;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Events;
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
        }

        protected override void OnLevelStarted()
        {
            _controller.Reset();
            _avatarId = InframeAvatar.CreateAvatar();
        }

        protected override void OnLevelStopped()
        {
            Player.OverlapDetectionProvider.UpdateOverlap(float2.zero, 0f);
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
            if (!HasAvatar) return;

            if (_respawnRequested) ApplyRespawn();

            DriveAvatar(_controller);

            var radius = _controller.RunData.avatarScale * AvatarRules.CollisionScale;
            _controller.RunData.avatarPosition = ClampToCameraView(_controller.RunData.avatarPosition, radius);

            // The clamp above keeps the REAL radius - an i-framed avatar is still bounded by the camera.
            // Only the collision query is told the avatar is not there: CircleCollisionData.IsValid
            // requires Radius > 0, so a zero skips the whole pass rather than merely ignoring its result.
            Player.OverlapDetectionProvider.UpdateOverlap(_controller.RunData.avatarPosition,
                _controller.InInvulnerability ? 0f : radius);

            // Stored back on purpose - AvatarData is a struct and SetRun writes its own per-frame
            // bookkeeping into it (see InframeAvatarService.GetAvatar).
            var avatarData = InframeAvatar.GetAvatar(_avatarId);
#if DEBUG // useful for debug purposes
            avatarData.SetInitData(_settings.InitData, ref GameData.LevelState);
            avatarData.SetSkin(_settings.FallbackSkin, ref GameData.LevelState);
#endif
            avatarData.SetRun(_controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, avatarData);
        }

        // ResetSession is the half that is easy to forget and impossible to miss once seen: a
        // cursor left where the player died drags the avatar straight back out of the checkpoint it
        // was just placed in. Dropping it reborns it on the avatar, exactly as a level start does.
        private void ApplyRespawn()
        {
            _respawnRequested = false;

            _controller.Reset();
            Controls.ResetSession();

            var camera = Player.LevelFrameState.FrameInstances.CameraTransform;
            _controller.RunData.avatarPosition = CheckpointMath.ResolveSpawn(_pendingRespawn,
                camera, GameData.LevelState.Settings.Seed);

            _pendingRespawn = null;
        }

        protected override void InteractOnPerformedImpl(InputAction.CallbackContext ctx)
        {
            _controller.Blink();
        }
    }
}