using BH.GamePlayer;
using BH.SDK.Models.Enums.Settings;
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

        private int _avatarId = -1;
        private bool HasAvatar => _avatarId >= 0;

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

        protected override void OnLevelSimulated(bool frameChanged)
        {
            if (!HasAvatar) return;

            DriveAvatar(_controller);

            var radius = _controller.RunData.avatarScale * _settings.ControllerSettings.collisionScale;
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

        protected override void InteractOnPerformedImpl(InputAction.CallbackContext ctx)
        {
            _controller.Blink();
        }
    }
}