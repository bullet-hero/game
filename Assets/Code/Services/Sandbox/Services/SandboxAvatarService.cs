using BH.GamePlayer;
using BH.SDK;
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

namespace BH.Services.Sandbox.Services
{
    // The menu's MenuAvatarService with the player's hands on it: input on, the bot a switch rather
    // than a constant, and the lives ring counting whatever the side panel set. A DEATH PLAYS AS IT
    // DOES IN A RUN - the avatar leaves on GameDeath and comes back through Respawn, which
    // SandboxArenaService calls at the bottom of its slowdown - only there is no checkpoint, so it
    // comes back where a level start would put it.
    //
    // The side panel does not need a gate here: ControlPointerGuard is an allow-list, and the panel
    // is laid over the screen's `control-surface`, so a press on it never reaches a driver.

    /// <summary> The avatar the player steers in the sandbox. </summary>
    public class SandboxAvatarService : BaseAvatarService
    {
        private readonly GameCycleService _gameCycleService;
        private readonly AvatarController _controller;

        private int _avatarId = -1;
        private bool HasAvatar => _avatarId >= 0;
        private bool _respawnRequested;

        public SandboxAvatarService(AvatarSettings settings, PlayerService playerService,
            GameData gameData, KeybindingsService keybindings, GameCycleService gameCycleService,
            LevelPlayer player, InframeAvatarService inframeAvatar, ControlService controls,
            BotService bot)
            : base(playerService, gameData, keybindings, player, inframeAvatar, controls, bot)
        {
            _controller = new AvatarController(settings, gameData, player, gameCycleService);
            _gameCycleService = gameCycleService;
        }

        /// <summary> Where the avatar stands, in world units. </summary>
        public float2 AvatarPosition => _controller.RunData.avatarPosition;

        /// <summary> Total distance travelled since the sandbox opened. </summary>
        public double DistanceMoved => _controller.DistanceMoved;

        /// <summary> Total dashes since the sandbox opened. </summary>
        public long DashCount => _controller.DashCount;

        /// <summary> Whether the reflex bot plays instead of the player. </summary>
        public bool BotPlays { get; set; }

        protected override BotKind ActiveBot => BotPlays ? BotKind.Reflex : BotKind.None;

        public override void Initialize()
        {
            base.Initialize();

            _gameCycleService.GameDamage.Subscribe(_controller.Damage).AddTo(Disposables);
            _gameCycleService.GameDeath.Subscribe(_ => _controller.Despawn()).AddTo(Disposables);
        }

        /// <summary> Brings the avatar back on the next simulated frame, as freshly as a level start. </summary>
        public void Respawn() => _respawnRequested = true;

        protected override void OnLevelStarted()
        {
            _controller.Reset(true);
            CreateAvatarWithRun();
        }

        // THE FIRST FRAME A NEW AVATAR IS DRAWN ON IS THIS ONE - see MenuAvatarService, which this
        // follows line for line: the run data is pushed at creation so no pose at the origin shows.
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

        private void DestroyAvatar()
        {
            if (!HasAvatar) return;

            InframeAvatar.DestroyAvatar(_avatarId);
            _avatarId = -1;
        }

        protected override void OnLevelSimulated(bool frameChanged)
        {
            // Above the guard, as in GameAvatarService: a death has already removed the avatar, and
            // the respawn is what brings it back.
            if (_respawnRequested) ApplyRespawn();

            if (!HasAvatar) return;

            DriveAvatar(_controller);

            _controller.SetLives(GameData.PlayerInfo.Initialized ? GameData.PlayerInfo.LifeCount : 0,
                _gameCycleService.LifeCount);
            _controller.HitboxOpacity = GameData.Settings?.Interface?.HitboxRingOpacity
                                        ?? InterfaceSettings.DefaultHitboxRingOpacity;
            _controller.ShatterEffect = GameData.Settings?.Graphics?.Avatar?.Render ?? true;

            var radius = _controller.RunData.avatarScale * AvatarRules.CollisionScale;
            _controller.RunData.avatarPosition = ClampToCameraView(_controller.RunData.avatarPosition, radius);

            Player.OverlapDetectionProvider.UpdateOverlap(_controller.RunData.avatarPosition,
                _controller.InInvulnerability ? 0f : radius);

            var avatarData = InframeAvatar.GetAvatar(_avatarId);
            avatarData.SetRun(_controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, avatarData);

            if (_controller.IsDespawned) DestroyAvatar();
        }

        // Controls.ResetSession is the half that is easy to forget: a cursor left where the player
        // died drags the avatar straight back out of the spot it was just put on.
        private void ApplyRespawn()
        {
            _respawnRequested = false;

            _controller.Reset(true);
            Controls.ResetSession();
            if (!HasAvatar) CreateAvatarWithRun();

            _controller.RunData.avatarPosition = defaults.position;
        }
    }
}
