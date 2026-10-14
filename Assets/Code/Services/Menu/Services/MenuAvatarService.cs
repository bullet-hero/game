using BH.GamePlayer;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Bots;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Keybindings;
using UniRx;
using Unity.Mathematics;
using UnityEngine.InputSystem;

namespace BH.Services.Menu.Services
{
    // GameAvatarService minus checkpoints and respawn. It needs no gate: the only level the menu loads is
    // BackgroundBotService's, so under any other background no avatar event is raised.

    /// <summary> The avatar the reflex bot plays behind the menu's buttons. </summary>
    public class MenuAvatarService : BaseAvatarService
    {
        private readonly AvatarSettings _settings;
        private readonly GameCycleService _gameCycleService;
        private readonly AvatarController _controller;

        private int _avatarId = -1;
        private bool HasAvatar => _avatarId >= 0;

        /// <summary> Where the avatar stands, in world units. Read by the arena's attacks - the aimed
        /// one needs a target and the bloom needs somewhere NOT to land. </summary>
        public float2 AvatarPosition => _controller.RunData.avatarPosition;

        public MenuAvatarService(AvatarSettings settings, PlayerService playerService,
            GameData gameData, KeybindingsService keybindings, GameCycleService gameCycleService,
            LevelPlayer player, InframeAvatarService inframeAvatar, ControlService controls,
            BotService bot)
            : base(playerService, gameData, keybindings, player, inframeAvatar, controls, bot)
        {
            _controller = new AvatarController(settings, gameData, player, gameCycleService);
            _settings = settings;
            _gameCycleService = gameCycleService;
        }

        // A CONSTANT, not GameData.PlayerInfo.Bot. The arena is not a launch and offers no choice:
        // only the reflex bot fits a screen whose content is emitted a frame at a time, and the picker
        // that belongs to a run lives on LevelView.
        protected override BotKind ActiveBot => BotKind.Reflex;

        // The human is clicking buttons, and a pointer-driven device reads the same mouse below UI Toolkit:
        // refusing input stops the Settings click from walking this avatar. AllowSimulation is untouched.
        protected override bool AllowInput => false;

        public override void Initialize()
        {
            base.Initialize();

            _gameCycleService.GameDamage.Subscribe(_controller.Damage).AddTo(Disposables);
        }

        protected override void OnLevelStarted()
        {
            _controller.Reset(true);
            CreateAvatarWithRun();
        }

        // The first frame a new avatar is drawn on is this one: inframe objects are seeded from INIT data,
        // so push the run data here; AvatarController.Spawn zeroes the scale (the other half).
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
            DestroyAvatar();
        }

        // The arena is torn down with its scope, which cannot wait for a departure to play - see
        // GameAvatarService.DestroyAvatarNow for why that is the honest trade rather than a gap.
        private void DestroyAvatar()
        {
            if (!HasAvatar) return;

            InframeAvatar.DestroyAvatar(_avatarId);
            _avatarId = -1;
        }

        protected override void OnLevelSimulated(bool frameChanged)
        {
            if (!HasAvatar) return;

            DriveAvatar(_controller);

            // Immortal, so the ring is the hitbox alone: it draws, and no segment ever dims. The
            // arena's avatar takes hits and keeps playing (see BackgroundBotService), so a ring
            // counting lives would be counting something that never runs out.
            _controller.SetLives(0, 0);
            _controller.HitboxOpacity = GameData.Settings?.Interface?.HitboxRingOpacity
                                        ?? InterfaceSettings.DefaultHitboxRingOpacity;
            _controller.ShatterEffect = GameData.Settings?.Graphics?.Avatar?.Render ?? true;
            _controller.FilledCellCount = InframeAvatar.FilledCellCount;

            var radius = _controller.CollisionRadius;
            _controller.RunData.avatarPosition = ClampToCameraView(_controller.RunData.avatarPosition, radius);

            // The clamp above keeps the REAL radius - an i-framed avatar is still bounded by the
            // camera. Only the collision query is told it is not there.
            Player.OverlapDetectionProvider.UpdateOverlap(_controller.RunData.avatarPosition,
                _controller.InInvulnerability ? 0f : radius);

            // Stored back on purpose - AvatarData is a struct and SetRun writes its own per-frame
            // bookkeeping into it.
            var avatarData = InframeAvatar.GetAvatar(_avatarId);
            avatarData.SetRun(_controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, avatarData);

            // The decorative half of MULTIPLAYER_PLAN.md's asynchronous removal. It is here so the three
            // avatar services share ONE lifecycle the day anything calls Despawn.
            if (_controller.IsDespawned) DestroyAvatar();
        }
    }
}