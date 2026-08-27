using System;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Bots;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Controls;
using UniRx;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    // The generic per-frame avatar plumbing, shared by the game screen and the in-editor preview. What
    // changed with the control rewrite: movement and dash no longer come from KeybindingsService at all.
    // A subclass asks GetInput(context) once per simulated frame and gets one AvatarInput - a cursor to
    // chase or a direction to move in, plus whether a dash was requested - whatever device produced it.
    //
    // Dash used to be two InputAction subscriptions (Space and Shift) plus a third one for the on-screen
    // button's "virtual space". It is now a flag on the sample, because every device binds its own dash:
    // keys on a keyboard, buttons on a pad, a second finger on a phone, a screen button under a gyro.
    // Space stays a keybinding in the EDITOR, where it means play/pause and not dash.
    //
    // The same settings drive the avatar wherever it lives - the game screen or the editor's preview.
    // There is no per-screen control gate: the editor's own tooling (gizmo drags, timeline scrubbing,
    // text fields) is driven by the editor's own input, and AllowInput plus UIFocusUtils already keep the
    // two from fighting.

    public abstract class BaseAvatarService : IInitializable, IDisposable
    {
        private readonly PlayerService _playerService;

        public readonly LevelPlayer Player;
        public readonly KeybindingsService Keybindings;
        public readonly GameData GameData;
        public readonly InframeAvatarService InframeAvatar;
        public readonly ControlService Controls;
        public readonly BotService Bot;

        protected readonly CompositeDisposable Disposables = new();

        protected BaseAvatarService(PlayerService playerService, GameData gameData,
            KeybindingsService keybindings, LevelPlayer player, InframeAvatarService inframeAvatar,
            ControlService controls, BotService bot)
        {
            _playerService = playerService;
            GameData = gameData;
            Keybindings = keybindings;
            Player = player;
            InframeAvatar = inframeAvatar;
            Controls = controls;
            Bot = bot;
        }

        public virtual void Initialize()
        {
            // _playerService.LevelInitialized.Subscribe(_ => OnLevelInitialized()).AddTo(Disposables);
            // _playerService.LevelDisposed.Subscribe(_ => OnLevelDisposed()).AddTo(Disposables);
            _playerService.LevelStarted.Subscribe(_ => OnLevelStartedImpl()).AddTo(Disposables);
            _playerService.LevelStopped.Subscribe(_ => OnLevelStopped()).AddTo(Disposables);
            _playerService.LevelSimulated.Subscribe(OnLevelSimulated).AddTo(Disposables);

            Keybindings.SubscribeInteract(InteractOnPerformed).AddTo(Disposables);
        }

        public void Dispose()
        {
            Disposables.Dispose();
        }

        // Two gates, not one, and the split is the point. AllowInput is narrowed by subclasses with
        // questions about the HUMAN's hands - is a gizmo being dragged, is a text field focused - and
        // none of those say anything about whether the level should go on being played. The bot
        // answers to the simulation's own gate instead.

        /// <summary> Is the level actually running? </summary>
        protected bool AllowSimulation => _playerService.AllowInput;

        protected virtual bool AllowInput => AllowSimulation;
        protected bool IsLevelStarted => _playerService.IsStarted;

        /// <summary> Which bot currently drives this avatar instead of a device, if any. The screen
        /// decides: the launch's own choice in game, a preference in the editor. </summary>
        protected virtual BotKind ActiveBot => BotKind.None;

        protected abstract void OnLevelStarted();
        protected abstract void OnLevelStopped();
        protected abstract void OnLevelSimulated(bool frameChanged);

        private void OnLevelStartedImpl()
        {
            // A fresh level starts with no leading device and no cursor: whichever device the player
            // touches first takes over, and the cursor is born on the avatar rather than wherever the
            // previous level left it.
            Controls.ResetSession();
            OnLevelStarted();
        }

        private void InteractOnPerformed(InputAction.CallbackContext ctx)
        {
            if (!AllowInput) return;
            InteractOnPerformedImpl(ctx);
        }

        protected abstract void InteractOnPerformedImpl(InputAction.CallbackContext ctx);

        /// <summary> This frame's control input for this avatar, or nothing while input is blocked.
        /// The radius is the avatar's own, and bounds the cursor exactly as it bounds the avatar;
        /// <paramref name="inDamage"/> is the controller's own knockback window, which the cursor is
        /// suppressed across - see <see cref="CursorDamageGate"/>. </summary>
        protected AvatarInput GetInput(float2 avatarPosition, float cursorRadius, bool inDamage)
        {
            if (!AllowInput) return AvatarInput.None;
            return Controls.GetInput(avatarPosition, cursorRadius, inDamage);
        }

        // THE SINGLE SUBSTITUTION POINT, AND A BOT MAY DECLINE IT. TryGetInput answering false is an
        // ordinary outcome rather than an error - a bot that is chosen but not implemented, or one
        // that has nothing to say about this level - and what it means is exactly what the line below
        // does with it: the player keeps their own device, on this frame, with nothing else told.

        /// <summary> This frame's input for one controller, from whichever SOURCE currently owns it -
        /// a bot, or the device the player is holding. </summary>
        protected AvatarInput GetInput(AvatarController controller)
        {
            if (AllowSimulation && Bot.TryGetInput(ActiveBot, controller, out var botInput))
                return botInput;

            return GetInput(controller.RunData.avatarPosition, controller.CollisionRadius,
                controller.InDamage);
        }

        /// <summary> Runs one frame of the controller against the current input, including the dash. Dash
        /// is applied BEFORE the move so the dash speed applies on the very frame it was requested -
        /// applying it after would waste a frame of a fixed-length dash. </summary>
        protected AvatarInput DriveAvatar(AvatarController controller)
        {
            var input = GetInput(controller);

            if (input.DashPressed)
                controller.Dash(input.GetDashDirection(controller.RunData.avatarPosition));

            controller.UpdateAvatar(input);
            return input;
        }

        protected float2 ClampToCameraView(float2 position, float radius)
        {
            var cameraTransform = Player.LevelFrameState.FrameInstances.CameraTransform;
            return CollisionUtils.ClampCircleInRect(position, radius, cameraTransform);
        }
    }
}