using BH.GamePlayer;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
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
            LevelPlayer player, InframeAvatarService inframeAvatar)
            : base(playerService, gameData, keybindings, player, inframeAvatar)
        {
            _controller = new AvatarController(settings, gameData, player, gameCycleService);
            _settings = settings;
            _gameCycleService = gameCycleService;
        }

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

            _controller.UpdateAvatar(GetDirection());
            
            var radius = _controller.RunData.avatarScale * _settings.ControllerSettings.collisionScale;
            _controller.RunData.avatarPosition = ClampToCameraView(_controller.RunData.avatarPosition, radius);
            Player.OverlapDetectionProvider.UpdateOverlap(_controller.RunData.avatarPosition, radius);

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
        protected override void SpaceOnPerformedImpl(InputAction.CallbackContext ctx)
        {
            _controller.Dash(Keybindings.MoveDirection);
        }
        protected override void SprintOnPerformedImpl(InputAction.CallbackContext ctx)
        {
            _controller.Dash(Keybindings.MoveDirection);
        }
    }
}