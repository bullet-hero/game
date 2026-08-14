using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Controls;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Controls;
using UniRx;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

using MouseButton = BH.SDK.Models.Enums.Controls.MouseButton;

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
        private readonly GizmosInputService _gizmosInput;
        private readonly VisualElement _inputPanel;

        private int _avatarId = -1;

        public AvatarController Controller { get; }
        public bool Active { get; private set; }
        public bool HasAvatar => _avatarId >= 0;

        public const bool ActiveDefault = true;

        /// <summary>Keys this screen takes from the control core for as long as it is up.</summary>
        private const KeyBindingMask EditorClaimedKeys = KeyBindingMask.Space;

        /// <summary>Which button steers the preview avatar here - the primary one belongs to the viewport
        /// (pan, select, gizmo drags), so steering takes the other.</summary>
        private const MouseButton EditorHoldButton = MouseButton.Right;

        // Block avatar input only while UI Toolkit focus is actually inside a text-accepting field
        // (name field, a frame/layer IntegerField, ...) - otherwise WASD/Shift typed as characters
        // there would also move/dash the preview avatar. Same deny-list pattern already used to
        // guard raw InputSystem shortcuts elsewhere (see UIFocusUtils.IsEditingText's own doc
        // comment for Delete/Space). Previously used an allow-list (focus strictly inside
        // "input-panel"), which incorrectly blocked WASD whenever ANY other panel/element held
        // focus - e.g. simply opening the right (Inspector) panel, with nothing being typed at all.
        //
        // A gizmo drag is the second block. The two no longer share a button (steering moved to the
        // secondary one, see EditorHoldButton), so this is no longer a conflict over one press - it is
        // that a handle drag is an authoring gesture, and an avatar wandering off mid-drag because the
        // other button happened to be down is never what was asked for. EditorInputCameraView keeps the
        // camera out of that gesture through ClaimPointer; the avatar reads the mouse straight off the
        // Input System and cannot be kept out the same way, so it asks here instead.
        protected override bool AllowInput => base.AllowInput
                                              && !_gizmosInput.IsDragging
                                              && !UIFocusUtils.IsEditingText(_inputPanel);

        public EditorAvatarService(AvatarSettings settings, PlayerService playerService,
            GameData gameData, KeybindingsService keybindings, GameCycleService gameCycleService,
            LevelPlayer player, InframeAvatarService inframeAvatar, ControlService controls,
            GizmosInputService gizmosInput, VisualElement inputPanel)
            : base(playerService, gameData, keybindings, player, inframeAvatar, controls)
        {
            Controller = new AvatarController(settings, gameData, player, gameCycleService);
            _settings = settings;
            _gameCycleService = gameCycleService;
            _gizmosInput = gizmosInput;
            _inputPanel = inputPanel;
        }

        public override void Initialize()
        {
            base.Initialize();

            // Space belongs to this screen: it is play/pause here (EditorView.OnSpacePerformed), so the
            // control core must not read it as a dash while the editor is up - whatever the player has
            // it bound to, and without that binding changing. Released with the scope, since
            // ControlService is a root singleton that outlives every screen.
            Controls.ClaimKeys(EditorClaimedKeys);
            Disposables.Add(Disposable.Create(() => Controls.ReleaseKeys(EditorClaimedKeys)));

            // Same shape, same reason, one layer over: the primary mouse button is this screen's own
            // (EditorInputCameraView pans, selects and drags handles with it), so steering is pointed at
            // the secondary one for as long as the editor is up - without the player's authored button
            // changing anywhere, since that one is what the game screen keeps using.
            Controls.OverrideHoldButton(EditorHoldButton);
            Disposables.Add(Disposable.Create(() => Controls.ClearHoldButtonOverride()));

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

        // Called explicitly by EditorService right before it disposes the level/leaves the editor
        // scope (both a normal exit and an Editor -> Game round trip, which would otherwise leave
        // this preview avatar's inframe entity alongside GameAvatarService's own). Not left to run
        // reactively off PlayerService.LevelStopped alone: VContainer's dispose order across
        // independently-registered scope singletons isn't guaranteed, so this service's own
        // Dispose() (which unsubscribes LevelStopped, see BaseAvatarService) can run BEFORE
        // PlayerService.DisposeLevel() fires it, leaking the avatar.
        //
        // Guarded on LevelState.Initialized: on a normal (non-round-trip) editor exit, root-scope
        // teardown can already have disposed LevelState's own NativeCollections by the time this
        // runs (VContainer dispose order across independent singletons, same caveat as above) -
        // DestroyAvatar's removal calls would otherwise throw against already-disposed collections
        // instead of just being a no-op (there's nothing left to clean up at that point anyway).
        public void DestroyIfExists()
        {
            if (HasAvatar && GameData.LevelState.Initialized) DestroyAvatar();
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

            DriveAvatar(Controller);

            var radius = Controller.RunData.avatarScale * _settings.ControllerSettings.collisionScale;
            Controller.RunData.avatarPosition = ClampToCameraView(Controller.RunData.avatarPosition, radius);
            Player.OverlapDetectionProvider.UpdateOverlap(Controller.RunData.avatarPosition, radius);

            // Stored back on purpose - AvatarData is a struct and SetRun writes its own per-frame
            // bookkeeping into it (see InframeAvatarService.GetAvatar).
            var avatarData = InframeAvatar.GetAvatar(_avatarId);
            avatarData.SetRun(Controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, avatarData);
        }

        protected override void InteractOnPerformedImpl(InputAction.CallbackContext ctx)
        {
            Controller.Blink();
        }
        // Space is NOT a dash here: it toggles play/pause in the editor (EditorView.OnSpacePerformed),
        // which is why dash never went through that binding on this screen. Each device now carries its
        // own dash source, so a keyboard player dashes on whatever KeyboardMouse.DashKeys says - Shift by
        // default, exactly what this screen used to bind by hand.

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
