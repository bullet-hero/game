using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using UniRx;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Services
{
    // Preview/test avatar for the in-game level editor - mirrors GameAvatarService's movement/
    // collision behavior, but its existence is opt-in (see Active/SetActive, driven by the
    // "editor-player-active" toolbar button in EditorView) and never blocks on the whole
    // level-play flow.
    public class EditorAvatarService : BaseAvatarService
    {
        private readonly AvatarSettings _settings;
        private readonly GameCycleService _gameCycleService;
        private readonly VisualElement _inputPanel;

        private int _avatarId = -1;

        public AvatarController Controller { get; }
        public bool Active { get; private set; }
        public bool HasAvatar => _avatarId >= 0;

        public const bool ActiveDefault = true;

        // Only accept avatar input while UI Toolkit focus is on the "input-panel" viewport itself
        // (or one of its descendants) - otherwise WASD/Space/Shift typed while focus is on an
        // inspector field, hierarchy tree, etc. would also move/dash the preview avatar.
        protected override bool AllowInput => base.AllowInput && UIFocusUtils.IsFocusInside(_inputPanel);

        public EditorAvatarService(AvatarSettings settings, PlayerService playerService,
            GameData gameData, KeybindingsService keybindings, GameCycleService gameCycleService,
            LevelPlayer player, InframeAvatarService inframeAvatar, VisualElement inputPanel)
            : base(playerService, gameData, keybindings, player, inframeAvatar)
        {
            Controller = new AvatarController(settings, gameData, player, gameCycleService);
            _settings = settings;
            _gameCycleService = gameCycleService;
            _inputPanel = inputPanel;
        }

        public override void Initialize()
        {
            base.Initialize();

            _gameCycleService.GameDamage.Subscribe(OnDamage).AddTo(Disposables);
            SetActive(ActiveDefault); // from start in must be active
        }

        // The preview avatar should react to damage (blink/knockback) same as in-game, but must
        // never actually die from it. GameCycleService.ProcessDamage decrements LifeCount, fires
        // GameDamage (which synchronously reaches this subscriber), and only then checks
        // LifeCount <= 0 to trigger death - refilling LifeCount here keeps it above 0 before that
        // check ever runs, so ProcessDeath never fires.
        private void OnDamage(CollisionResult collisionResult)
        {
            Controller.Damage(collisionResult);
            _gameCycleService.Start();
        }

        public void SetActive(bool active)
        {
            if (Active == active) return;
            Active = active;

            if (!IsLevelStarted) return;
            if (Active) CreateAvatar();
            else DestroyAvatar();
        }

        protected override void OnLevelStarted()
        {
            Controller.Reset();
            // Reset() falls back to AvatarSettings.DefaultRunData's own configured position -
            // every fresh level load should instead always start the preview avatar at the origin.
            Controller.RunData.avatarPosition = float2.zero;
            if (Active) CreateAvatar();
        }
        protected override void OnLevelStopped()
        {
            Player.OverlapDetectionProvider.UpdateOverlap(float2.zero, 0f);
            if (HasAvatar) DestroyAvatar();
        }
        protected override void OnLevelSimulated(bool frameChanged)
        {
            if (!HasAvatar) return;

            Controller.UpdateAvatar(GetDirection());

            var radius = Controller.RunData.avatarScale * _settings.ControllerSettings.collisionScale;
            Controller.RunData.avatarPosition = ClampToCameraView(Controller.RunData.avatarPosition, radius);
            Player.OverlapDetectionProvider.UpdateOverlap(Controller.RunData.avatarPosition, radius);

            var avatarData = InframeAvatar.GetAvatar(_avatarId);
#if DEBUG // useful for debug purposes
            avatarData.SetInitData(_settings.InitData, ref GameData.LevelState);
            avatarData.SetSkin(_settings.FallbackSkin, ref GameData.LevelState);
#endif
            avatarData.SetRun(Controller.RunData, ref GameData.LevelState);
        }

        protected override void InteractOnPerformedImpl(InputAction.CallbackContext ctx)
        {
            Controller.Blink();
        }
        // Space already toggles play/pause in the editor (see EditorView.OnSpacePerformed) -
        // dashing on Space here would fight that binding, so dash is only reachable via Sprint.
        protected override void SpaceOnPerformedImpl(InputAction.CallbackContext ctx) { }
        protected override void SprintOnPerformedImpl(InputAction.CallbackContext ctx)
        {
            Controller.Dash(Keybindings.MoveDirection);
        }

        private void CreateAvatar()
        {
            _avatarId = InframeAvatar.CreateAvatar();
            _gameCycleService.Start();
        }
        private void DestroyAvatar()
        {
            InframeAvatar.DestroyAvatar(_avatarId);
            _avatarId = -1;
        }
    }
}
