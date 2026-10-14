using BH.GamePlayer;
using BH.SDK.Models.SettingGroups;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Bots;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Controls;
using Unity.Mathematics;
using UnityEngine.InputSystem;

namespace BH.Services.AvatarHub.Services
{
    // The menu avatar with a showcase walk instead of the reflex bot (an empty arena gives it nothing to
    // dodge), handed to the player at the bottom-left switch. Immortal: the damage slider sets the look.

    /// <summary> The avatar the Avatar Hub shows the worn skin on. </summary>
    public class AvatarHubAvatarService : BaseAvatarService
    {
        private readonly AvatarController _controller;

        private int _avatarId = -1;
        private double _lastTime;
        private bool HasAvatar => _avatarId >= 0;

        public AvatarHubAvatarService(AvatarSettings settings, PlayerService playerService,
            GameData gameData, KeybindingsService keybindings, GameCycleService gameCycleService,
            LevelPlayer player, InframeAvatarService inframeAvatar, ControlService controls,
            BotService bot)
            : base(playerService, gameData, keybindings, player, inframeAvatar, controls, bot)
        {
            _controller = new AvatarController(settings, gameData, player, gameCycleService);
        }

        /// <summary> Whether the showcase walk drives the avatar instead of the player. </summary>
        public bool BotPlays { get; set; } = true;

        /// <summary> How much of the body is shown lost, 0 whole to 1 down to its last cell. </summary>
        public float Damage { get; set; }

        /// <summary> Where the avatar may go, in world units: the part of the view the panel leaves free,
        /// centred on the world origin. </summary>
        public float2 HalfArea { get; set; } = new(4f, 3f);

        protected override bool TryGetScriptedInput(AvatarController controller, out AvatarInput input)
        {
            input = AvatarInput.None;
            if (!BotPlays) return false;

            var time = GameData.PlayerTime.Time;
            var half = math.max(HalfArea - controller.CollisionRadius * 2f, 0.1f);
            var dash = AvatarWander.DashesBetween(_lastTime, time);
            _lastTime = time;

            input = AvatarInput.FromTarget(AvatarWander.Target(time, half), dash);
            return true;
        }

        protected override void OnLevelStarted()
        {
            _controller.Reset(true);
            _lastTime = GameData.PlayerTime.Time;

            _avatarId = InframeAvatar.CreateAvatar();
            var created = InframeAvatar.GetAvatar(_avatarId);
            created.SetRun(_controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, created);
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

            _controller.SetLives(0, 0);
            _controller.HitboxOpacity = GameData.Settings?.Interface?.HitboxRingOpacity
                                        ?? InterfaceSettings.DefaultHitboxRingOpacity;
            _controller.ShatterEffect = GameData.Settings?.Graphics?.Avatar?.Render ?? true;
            _controller.FilledCellCount = InframeAvatar.FilledCellCount;

            // After the controller's own easing, so the slider is the look and nothing eases it back.
            _controller.RunData.wholeness =
                math.lerp(1f, ShatterGridMath.MinWholeness(_controller.FilledCellCount), math.saturate(Damage));

            var radius = _controller.CollisionRadius;
            _controller.RunData.avatarPosition = math.clamp(_controller.RunData.avatarPosition,
                radius - HalfArea, HalfArea - radius);

            var avatarData = InframeAvatar.GetAvatar(_avatarId);
            avatarData.SetRun(_controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, avatarData);
        }
    }
}
