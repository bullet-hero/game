using System;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Bots;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Services
{
    // The editor's preview avatar: opt-in (Active/SetActive, the "editor-player-active" button), never blocks
    // level play. Why it claims keys, buttons and touches: Docs/Editor/PREVIEW_AVATAR.md
    public class EditorAvatarService : BaseAvatarService
    {
        private readonly AvatarSettings _settings;
        private readonly GameCycleService _gameCycleService;
        private readonly GizmosInputService _gizmosInput;
        private readonly GizmosModeService _gizmosMode;
        private readonly EditorInputCameraView _inputCamera;
        private readonly VisualElement _inputPanel;

        private readonly Subject<bool> _touchOwnershipChanged = new();

        private int _avatarId = -1;

        public AvatarController Controller { get; }
        public bool Active { get; private set; }
        public bool HasAvatar => _avatarId >= 0;

        // A preference whose default is OFF on every platform: the preview player owns the viewport's touches
        // while it exists.

        /// <summary> Whether the preview player starts switched on. </summary>
        public bool ActiveDefault => GameData.Settings.GameEditor.Player.ActiveDefault;

        // What the toggle MEANS (author steering or the bot), read live off GameData so it applies without
        // recreating the avatar. Only the reflex bot fits here (no preparation, survives a scrub); choosing a
        // bot belongs to a RUN.

        /// <summary> Which bot drives the preview player, if any. </summary>
        protected override BotKind ActiveBot
            => _exportOverride ?? (Active && GameData.Settings.GameEditor.Player.BotControl
                ? BotKind.Reflex
                : BotKind.None);

        // A video export decides the avatar for its duration (none, reflex or warm bot); the author's toggle
        // is put back after. Both directions are IMMEDIATE: the export's pre-roll starts the moment this is
        // set.
        private BotKind? _exportOverride;
        private bool _activeBeforeExport;

        /// <summary> Set by the video export session: the bot that plays during the export, or
        /// <see cref="BotKind.None"/> for no avatar. Null hands the preview back to the author. </summary>
        public BotKind? ExportOverride
        {
            get => _exportOverride;
            set
            {
                if (_exportOverride == value) return;

                if (value.HasValue)
                {
                    if (!_exportOverride.HasValue) _activeBeforeExport = Active;
                    _exportOverride = value;
                    ApplyPresence(value.Value != BotKind.None);
                }
                else
                {
                    _exportOverride = null;
                    ApplyPresence(_activeBeforeExport);
                }

                RefreshTouchOwnership();
            }
        }

        private void ApplyPresence(bool present)
        {
            Active = present;
            if (!IsLevelStarted || !GameData.LevelState.Initialized) return;

            if (present && !HasAvatar)
            {
                Controller.Spawn(true);
                CreateAvatar();
            }
            else if (!present && HasAvatar)
            {
                DestroyAvatar();
            }
        }

        /// <summary> Whether the viewport's touches currently belong to the avatar, and when that
        /// changes. Consumed by EditorView, which says so on screen. </summary>
        public IObservable<bool> TouchOwnershipChanged => _touchOwnershipChanged;

        /// <summary> The current answer <see cref="TouchOwnershipChanged"/> last announced. </summary>
        public bool OwnsTouch { get; private set; }

        // EditorInputRoles' constants, not this service's: it performs the claim, it does not decide it.

        // Deny-list: block only while UI focus is in a text field (WASD typed there must not move the
        // avatar); an allow-list blocked WASD whenever any panel held focus. A gizmo drag blocks too: the
        // avatar reads the Input System directly.
        protected override bool AllowInput => base.AllowInput
                                              && !_gizmosInput.IsDragging
                                              && !UIFocusUtils.IsEditingText(_inputPanel);

        public EditorAvatarService(AvatarSettings settings, PlayerService playerService,
            GameData gameData, KeybindingsService keybindings, GameCycleService gameCycleService,
            LevelPlayer player, InframeAvatarService inframeAvatar, ControlService controls,
            GizmosInputService gizmosInput, GizmosModeService gizmosMode,
            EditorInputCameraView inputCamera, VisualElement inputPanel, BotService bot)
            : base(playerService, gameData, keybindings, player, inframeAvatar, controls, bot)
        {
            Controller = new AvatarController(settings, gameData, player, gameCycleService);
            _settings = settings;
            _gameCycleService = gameCycleService;
            _gizmosInput = gizmosInput;
            _gizmosMode = gizmosMode;
            _inputCamera = inputCamera;
            _inputPanel = inputPanel;
        }

        private KeyBindingMask _claimedKeys;

        private void OnSettingsChangedReclaim(UserSettings settings)
        {
            ClaimPlayPauseKey();
            RefreshTouchOwnership();
        }

        // Only the keys KeyBindingMask can name cross over (ShortcutKeyBindingMaskBridge); a
        // play/pause rebound to a key no dash can use has nothing to claim, which is the correct
        // answer rather than a degraded one.
        private void ClaimPlayPauseKey()
        {
            var wanted = ShortcutKeyBindingMaskBridge.ToMask(
                Keybindings.GetBindings(ShortcutId.EditorPlayPause));
            if (wanted == _claimedKeys) return;

            Controls.ReleaseKeys(_claimedKeys);
            _claimedKeys = wanted;
            Controls.ClaimKeys(_claimedKeys);
        }

        public override void Initialize()
        {
            base.Initialize();

            // Play/pause belongs to this screen, so the control core must not read its key as a dash. DERIVED
            // from the shortcut (rebindable), re-issued on a settings change (plain assignment, no refcount);
            // released with the scope.
            ClaimPlayPauseKey();
            GameData.OnSettingsChanged += OnSettingsChangedReclaim;
            Disposables.Add(Disposable.Create(() =>
            {
                GameData.OnSettingsChanged -= OnSettingsChangedReclaim;
                Controls.ReleaseKeys(_claimedKeys);
            }));

            // Same shape: the primary mouse button is this screen's own (EditorInputCameraView), so steering
            // is pointed at the secondary one while the editor is up; the player's authored button is
            // untouched.
            Controls.OverrideHoldButton(EditorInputRoles.AvatarSteeringButton);
            Disposables.Add(Disposable.Create(() => Controls.ClearHoldButtonOverride()));

            // Third claim of the same shape: viewport touches, claimed while an avatar exists, handed back
            // with the screen.
            Disposables.Add(Disposable.Create(() =>
            {
                OwnsTouch = false;
                _inputCamera.SetAvatarOwnsTouch(false);
                _touchOwnershipChanged.OnNext(false);
            }));
            Disposables.Add(_touchOwnershipChanged);

            _gameCycleService.GameDamage.Subscribe(OnDamage).AddTo(Disposables);
            SetActive(ActiveDefault); // from start in must be active
        }

        // Reacts to damage (blink, knockback) but never dies: GameDamage fires before ProcessDamage tests
        // LifeCount <= 0, so refilling LifeCount here keeps ProcessDeath from running. During a video export
        // a hit shows nothing at all.
        private void OnDamage(CollisionResult collisionResult)
        {
            if (_exportOverride == null) Controller.Damage(collisionResult);
            _gameCycleService.Start();
        }

        public void SetActive(bool active)
        {
            if (Active == active) return;
            Active = active;

            if (!IsLevelStarted) return;

            // Spawn, not Reset: re-enabling must not teleport the avatar to the origin. Turning it OFF is a
            // request: the departure plays and OnLevelSimulated's IsDespawned branch removes it; Active is
            // already false meanwhile.
            if (Active)
            {
                Controller.Spawn(true);
                CreateAvatar();
            }
            else
            {
                Controller.Despawn();
            }
        }

        // Called explicitly before the level is disposed: VContainer's dispose order across singletons is not
        // guaranteed, so reactive LevelStopped cleanup can run too late. Guarded on LevelState.Initialized
        // (its collections may be gone).
        public void DestroyIfExists()
        {
            if (HasAvatar && GameData.LevelState.Initialized) DestroyAvatar();
        }

        protected override void OnLevelStarted()
        {
            Controller.Reset(true);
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

            DriveAvatarGated();

            // LifeCount is refilled on every hit, so the ring is permanently full: the honest picture of a
            // preview.
            Controller.SetLives(0, 0);
            Controller.HitboxOpacity = GameData.Settings?.Interface?.HitboxRingOpacity
                                       ?? InterfaceSettings.DefaultHitboxRingOpacity;
            Controller.ShatterEffect = GameData.Settings?.Graphics?.Avatar?.Render ?? true;

            var radius = Controller.RunData.avatarScale * AvatarRules.CollisionScale;
            Controller.RunData.avatarPosition = ClampToCameraView(Controller.RunData.avatarPosition, radius);

            // Same i-frame gate as the game screen (GameAvatarService). Visible cost: ColliderOverlayService
            // reads the circle from CircleData, so its fill blinks off across a dash - the only on-screen
            // tell that i-frames exist.
            Player.OverlapDetectionProvider.UpdateOverlap(Controller.RunData.avatarPosition,
                Controller.InInvulnerability ? 0f : radius);

            // Stored back on purpose - AvatarData is a struct and SetRun writes its own per-frame
            // bookkeeping into it (see InframeAvatarService.GetAvatar).
            var avatarData = InframeAvatar.GetAvatar(_avatarId);
            avatarData.SetRun(Controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, avatarData);

            // The decorative half of an asynchronous removal: nothing here requests a departure today, but
            // the three avatar services keep ONE lifecycle.
            if (Controller.IsDespawned) DestroyAvatar();
        }

        // DriveAvatar with one gate, on the dash alone: Shift dashes and also reaches half this screen's UI.
        // Moving stays ungated (denying it was the allow-list regression). "Focused elsewhere", not "here":
        // see UIFocusUtils.IsFocusOutside.
        private void DriveAvatarGated()
        {
            // The gate below is about the AUTHOR's hands - it exists so a Shift-click on a hierarchy
            // row cannot fling the preview player across the canvas - and says nothing about a bot.
            if (ActiveBot != BotKind.None)
            {
                DriveAvatar(Controller);
                return;
            }

            var input = GetInput(Controller.RunData.avatarPosition, Controller.CollisionRadius,
                Controller.InDamage);

            if (input.DashPressed && !UIFocusUtils.IsFocusOutside(_inputPanel))
                Controller.Dash(input);

            Controller.UpdateAvatar(input);
        }
        // Space is NOT a dash here (it toggles play/pause, EditorView.OnSpacePerformed); each device carries
        // its own dash source.

        private void CreateAvatar()
        {
            _avatarId = InframeAvatar.CreateAvatar();

            // The first frame a new avatar is drawn on is THIS one: AvatarData.Add seeds the INIT pose at the
            // origin and the run data only arrives in OnLevelSimulated. With AvatarController.Spawn zeroing
            // the scale it is correct AND invisible.
            var created = InframeAvatar.GetAvatar(_avatarId);
            created.SetRun(Controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, created);

            _gameCycleService.Start();

            RefreshTouchOwnership();
        }

        private void DestroyAvatar()
        {
            InframeAvatar.DestroyAvatar(_avatarId);
            _avatarId = -1;

            RefreshTouchOwnership();
        }

        // Touches go to the avatar only when the AUTHOR steers it (a bot-driven preview reads none). Read
        // live off the setting, not Active: a departure plays with Active false, and a bot must not grab the
        // viewport while leaving.

        /// <summary> Re-derives who owns the viewport's touches and announces it when that changed. </summary>
        private void RefreshTouchOwnership()
        {
            var owns = HasAvatar && !GameData.Settings.GameEditor.Player.BotControl && _exportOverride == null;
            if (owns == OwnsTouch) return;

            OwnsTouch = owns;
            _inputCamera.SetAvatarOwnsTouch(owns);
            _touchOwnershipChanged.OnNext(owns);

            // Handles that cannot be grabbed are worse than no handles. Dropping to None is one-way:
            // restoring the old mode on exit would undo a gizmo the author picked while the player was up.
            if (owns && GameData.Settings.GameEditor.Player.ResetGizmos)
                _gizmosMode.SetMode(GizmosMode.None);
        }
    }
}