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
    // Preview/test avatar for the in-game level editor - mirrors GameAvatarService's movement/
    // collision behavior, but its existence is opt-in (see Active/SetActive, driven by the
    // "editor-player-active" toolbar button in EditorView) and never blocks on the whole
    // level-play flow.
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

        // A preference rather than a constant, but one whose default is the same everywhere: OFF. The
        // preview player owns the viewport's touches for as long as it exists (see ViewportPointerRoles),
        // and a per-platform seed (desktop on, mobile off) meant the editor opened differently depending
        // on where it was opened. From the first launch this is the author's own.

        /// <summary> Whether the preview player starts switched on. </summary>
        public bool ActiveDefault => GameData.Settings.GameEditor.Player.ActiveDefault;

        // What the preview player's toggle currently MEANS: the author steering, or the bot. Read
        // live off GameData rather than latched, exactly as MultiRequiresHold is - it is a preference
        // of the person editing and has to take effect without recreating the avatar.
        //
        // THE EDITOR PICKS THE BOT AND THE AUTHOR PICKS WHETHER THERE IS ONE, which is why a bool
        // becomes a kind here rather than being stored as one. Only the reflex bot fits this screen:
        // it needs no preparation and it survives a scrub, where a baked route has nothing to replay
        // while the level is being changed under it. The choice between bots belongs to a RUN.

        /// <summary> Which bot drives the preview player, if any. </summary>
        protected override BotKind ActiveBot
            => _exportOverride ?? (Active && GameData.Settings.GameEditor.Player.BotControl
                ? BotKind.Reflex
                : BotKind.None);

        // A VIDEO EXPORT DECIDES THE AVATAR FOR ITS DURATION, over the author's own toggle: none at
        // all, the reflex bot (the default) or the warm bot playing it. The author's toggle
        // is remembered and put back when the override is cleared. Both directions are IMMEDIATE -
        // no arrival or departure animation is waited for, since the export's pre-roll starts the
        // moment this is set, and a departing avatar would be in the first frames.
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

        // Both of these are EditorInputRoles' constants, not this service's: what the editor takes
        // from the control core is a statement about who owns which input, and the same two answers
        // are what ResolveSecondaryPress and every shortcut guard are written against. This service
        // performs the claim; it does not decide it.

        // Block avatar input only while UI Toolkit focus is actually inside a text-accepting field
        // (name field, a frame/layer IntegerField, ...) - otherwise WASD/Shift typed as characters
        // there would also move/dash the preview avatar. Same deny-list pattern already used to
        // guard raw InputSystem shortcuts elsewhere (see UIFocusUtils.IsEditingText's own doc
        // comment for Delete/Space). Previously used an allow-list (focus strictly inside
        // "input-panel"), which incorrectly blocked WASD whenever ANY other panel/element held
        // focus - e.g. simply opening the right (Inspector) panel, with nothing being typed at all.
        //
        // A gizmo drag is the second block. The two no longer share a button (steering moved to the
        // secondary one, see EditorInputRoles.AvatarSteeringButton), so this is no longer a conflict
        // over one press - it is that a handle drag is an authoring gesture, and an avatar wandering
        // off mid-drag because the other button happened to be down is never what was asked for. EditorInputCameraView keeps the
        // camera out of that gesture through ClaimPointer; the avatar reads the mouse straight off the
        // Input System and cannot be kept out the same way, so it asks here instead.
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

            // Play/pause belongs to this screen, so the control core must not read the key it sits on
            // as a dash while the editor is up - whatever the player has that bound to, and without
            // the dash binding changing. Released with the scope, since ControlService is a root
            // singleton that outlives every screen.
            //
            // DERIVED from the shortcut rather than a const: play/pause is rebindable now, and a
            // claim frozen on Space would go on taking a key this screen no longer uses while
            // leaving the one it does. Re-issued on a settings change for the same reason - the
            // claim is plain assignment with no refcount, so releasing the old set first is what
            // keeps a rebind from leaking the previous key.
            ClaimPlayPauseKey();
            GameData.OnSettingsChanged += OnSettingsChangedReclaim;
            Disposables.Add(Disposable.Create(() =>
            {
                GameData.OnSettingsChanged -= OnSettingsChangedReclaim;
                Controls.ReleaseKeys(_claimedKeys);
            }));

            // Same shape, same reason, one layer over: the primary mouse button is this screen's own
            // (EditorInputCameraView pans, selects and drags handles with it), so steering is pointed at
            // the secondary one for as long as the editor is up - without the player's authored button
            // changing anywhere, since that one is what the game screen keeps using.
            Controls.OverrideHoldButton(EditorInputRoles.AvatarSteeringButton);
            Disposables.Add(Disposable.Create(() => Controls.ClearHoldButtonOverride()));

            // Third of the same shape: the viewport's touches are claimed for as long as an avatar
            // exists, and handed back with the screen. EditorInputCameraView dies with this scope too,
            // but a claim that is released only by its owner's disposal is a claim nobody has to
            // remember - same reasoning as the two above.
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

        // The preview avatar should react to damage (blink/knockback) same as in-game, but must
        // never actually die from it. GameCycleService.ProcessDamage decrements LifeCount, fires
        // GameDamage (which synchronously reaches this subscriber), and only then checks
        // LifeCount <= 0 to trigger death - refilling LifeCount here keeps it above 0 before that
        // check ever runs, so ProcessDeath never fires.
        //
        // DURING A VIDEO EXPORT A HIT DOES NOTHING VISIBLE: no blink, no knockback. A video shows the
        // level being played through, and a bot knocked off its line by a hit it was never going to
        // die from would only show the bot losing ground it then has to make up. The life count is
        // still refilled, for the same reason as above.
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

            // THE TOGGLE IS HOW THE PREVIEW AVATAR USUALLY APPEARS, and it went straight to
            // CreateAvatar - so the arrival animation existed and was never seen, since the only
            // path that started one was OnLevelStarted and the preview is off by default
            // (GameEditorSettings.Player.ActiveDefault). Spawn rather than Reset on purpose:
            // turning the preview back on must not teleport the avatar to the origin, and Reset
            // does far more than begin an arrival.
            //
            // Turning it OFF is a request now, not a removal: the departure plays and
            // OnLevelSimulated's IsDespawned branch takes the avatar away when it lands. Nothing
            // here waits - Active is already false, so everything that asks about it behaves as if
            // the avatar were gone while it finishes leaving.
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

            // The preview refills LifeCount on every hit so the avatar cannot die here, so the ring
            // is permanently full - which is the honest picture of a preview rather than a missing
            // one. This screen's own ColliderOverlayService draws the same circle filled on top;
            // that is two pictures of one truth, not a duplicate.
            Controller.SetLives(0, 0);
            Controller.HitboxOpacity = GameData.Settings?.Interface?.HitboxRingOpacity
                                       ?? InterfaceSettings.DefaultHitboxRingOpacity;
            Controller.ShatterEffect = GameData.Settings?.Graphics?.Avatar?.Render ?? true;

            var radius = Controller.RunData.avatarScale * AvatarRules.CollisionScale;
            Controller.RunData.avatarPosition = ClampToCameraView(Controller.RunData.avatarPosition, radius);

            // Same i-frame gate the game screen carries - see GameAvatarService. The visible cost is
            // this screen's own: ColliderOverlayService collects the player's circle from
            // OverlapDetectionProvider.CircleData, so the player's collider fill blinks off across a
            // dash. That is the honest picture of what the collision pass is testing, and the only
            // on-screen tell that i-frames exist at all.
            Player.OverlapDetectionProvider.UpdateOverlap(Controller.RunData.avatarPosition,
                Controller.InInvulnerability ? 0f : radius);

            // Stored back on purpose - AvatarData is a struct and SetRun writes its own per-frame
            // bookkeeping into it (see InframeAvatarService.GetAvatar).
            var avatarData = InframeAvatar.GetAvatar(_avatarId);
            avatarData.SetRun(Controller.RunData, ref GameData.LevelState);
            InframeAvatar.SetAvatar(_avatarId, avatarData);

            // The decorative half of Docs/Plans/MULTIPLAYER_PLAN.md's asynchronous removal: nothing on
            // this screen ever requests a departure today, so this line costs a comparison and
            // waits. It is here rather than only in the game so that the three avatar services keep
            // ONE lifecycle between them - the day anything does call Despawn, all three already
            // finish the job the same way.
            if (Controller.IsDespawned) DestroyAvatar();
        }

        // BaseAvatarService.DriveAvatar with one editor-only gate on the dash, and the dash alone.
        // Shift is what dashes on a keyboard (KeyboardMouse.DashKeys), and Shift is also pressed to
        // reach half of this screen's own UI - so a dash fired while the author was Shift-clicking a
        // hierarchy row or a field sent the preview player across the canvas for reasons that had
        // nothing to do with playing. Moving (WASD) deliberately keeps working the whole time: it is
        // continuous, it is what the preview is FOR, and denying it whenever a panel holds focus is
        // the exact regression the allow-list guard in AllowInput was replaced for.
        //
        // "Focused elsewhere" rather than "focused here": nothing on this screen is focusable by
        // default, so the ordinary state is no focus at all - see UIFocusUtils.IsFocusOutside.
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
        // Space is NOT a dash here: it toggles play/pause in the editor (EditorView.OnSpacePerformed),
        // which is why dash never went through that binding on this screen. Each device now carries its
        // own dash source, so a keyboard player dashes on whatever KeyboardMouse.DashKeys says - Shift by
        // default, exactly what this screen used to bind by hand.

        private void CreateAvatar()
        {
            _avatarId = InframeAvatar.CreateAvatar();

            // THE FIRST FRAME A NEW AVATAR IS DRAWN ON IS THIS ONE, not the first simulated frame.
            // AvatarData.Add seeds the inframe objects from the settings' INIT data - a pose at the
            // origin - and the run data only reaches them in OnLevelSimulated, so anything that
            // rendered in between showed that pose and then snapped into place. AvatarController
            // .Spawn zeroing the scale is the other half; together they make that first frame
            // correct AND invisible.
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

        // The viewport's touches go to the avatar only when the AUTHOR steers it. A bot-driven preview
        // reads no touch at all, so taking them away left a phone with a viewport that could not be
        // panned or selected in, under an indicator claiming the player owned it. The setting is read
        // live (the toggle flips mid-session through OnSettingsChanged), not Active: a departure plays
        // with Active already false, and a bot-driven avatar must not grab the viewport while leaving.

        /// <summary> Re-derives who owns the viewport's touches and announces it when that changed. </summary>
        private void RefreshTouchOwnership()
        {
            var owns = HasAvatar && !GameData.Settings.GameEditor.Player.BotControl && _exportOverride == null;
            if (owns == OwnsTouch) return;

            OwnsTouch = owns;
            _inputCamera.SetAvatarOwnsTouch(owns);
            _touchOwnershipChanged.OnNext(owns);

            // Handles that cannot be grabbed are worse than no handles: on a phone the viewport has
            // just gone deaf, so every gizmo on screen is now a control that ignores being touched.
            // Dropping to None is one-way on purpose - restoring the old mode on the way out would
            // undo an author's own click if they picked a gizmo while the player was up.
            if (owns && GameData.Settings.GameEditor.Player.ResetGizmos)
                _gizmosMode.SetMode(GizmosMode.None);
        }
    }
}