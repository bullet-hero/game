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
    // Dash is a flag on the AvatarInput sample (every device binds its own), never a KeybindingsService
    // action. The editor keeps Space as play/pause. No per-screen control gate: AllowInput plus UIFocusUtils
    // suffice.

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
        }

        public void Dispose()
        {
            Disposables.Dispose();
        }

        // Two gates: AllowInput answers about the human's hands (gizmo drag, text focus); the bot answers to
        // the simulation's own gate.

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

        /// <summary> This frame's control input for this avatar, or nothing while input is blocked.
        /// The radius is the avatar's own and bounds the cursor; the knockback window suppresses the
        /// cursor (<see cref="CursorDamageGate"/>), and a level that takes control away drops it. </summary>
        private AvatarInput GetPlayerInput(AvatarController controller)
        {
            if (!AllowInput) return AvatarInput.None;
            return Controls.GetInput(controller.RunData.avatarPosition, controller.CollisionRadius,
                controller.InDamage, !controller.TakesControl);
        }

        /// <summary> Input the screen makes up itself, ahead of any bot or device - a showcase walk, say.
        /// False hands the frame on. </summary>
        protected virtual bool TryGetScriptedInput(AvatarController controller, out AvatarInput input)
        {
            input = AvatarInput.None;
            return false;
        }

        // THE SINGLE SUBSTITUTION POINT. TryGetInput false is ordinary (bot unimplemented, or silent on this
        // level): the player keeps their own device for this frame.

        /// <summary> This frame's input for one controller, from whichever SOURCE currently owns it -
        /// a bot, or the device the player is holding. </summary>
        protected AvatarInput GetInput(AvatarController controller)
        {
            if (AllowSimulation && TryGetScriptedInput(controller, out var scripted))
                return scripted;

            if (AllowSimulation && Bot.TryGetInput(ActiveBot, controller, out var botInput))
                return botInput;

            return GetPlayerInput(controller);
        }

        /// <summary> Runs one frame of the controller against the current input, including the dash. Dash
        /// is applied BEFORE the move so the dash speed applies on the very frame it was requested -
        /// applying it after would waste a frame of a fixed-length dash. </summary>
        protected AvatarInput DriveAvatar(AvatarController controller)
        {
            var input = GetInput(controller);

            if (input.DashPressed)
                controller.Dash(input);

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