using BH.GamePlayer;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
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
    // The arena's avatar. It is GameAvatarService minus the two things a run has and a background
    // does not - checkpoints and a respawn - and it needs no gate of its own: the only level the menu
    // ever loads is BackgroundBotService's, so with any other background selected PlayerService
    // raises none of the events this subscribes to and no avatar is ever created.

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

        // THE HUMAN IS CLICKING BUTTONS, and the same mouse is what a pointer-driven control device
        // reads one layer below UI Toolkit. Refusing input here is what stops the click that opens
        // Settings from also walking this avatar across the screen. AllowSimulation - which the bot
        // answers to - is a different gate and is untouched by this.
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

            var radius = _controller.RunData.avatarScale * AvatarRules.CollisionScale;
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

            // The decorative half of Docs/Plans/MULTIPLAYER_PLAN.md's asynchronous removal: nothing on
            // this screen ever requests a departure today, so this line costs a comparison and
            // waits. It is here rather than only in the game so that the three avatar services keep
            // ONE lifecycle between them - the day anything does call Despawn, all three already
            // finish the job the same way.
            if (_controller.IsDespawned) DestroyAvatar();
        }

        // Interact is the one InputAction the avatar keeps, and nobody is pressing it at a menu the
        // bot is playing. Left wired rather than thrown, so the base class's contract holds.
        protected override void InteractOnPerformedImpl(InputAction.CallbackContext ctx)
        {
            _controller.Blink();
        }
    }
}