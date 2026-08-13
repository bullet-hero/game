using System;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using UniRx;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    public abstract class BaseAvatarService : IInitializable, IDisposable
    {
        private readonly PlayerService _playerService;
        
        public readonly LevelPlayer Player;
        public readonly KeybindingsService Keybindings;
        public readonly GameData GameData;
        public readonly InframeAvatarService InframeAvatar;

        protected readonly CompositeDisposable Disposables = new();

        protected BaseAvatarService(PlayerService playerService, GameData gameData,
            KeybindingsService keybindings, LevelPlayer player, InframeAvatarService inframeAvatar)
        {
            _playerService = playerService;
            GameData = gameData;
            Keybindings = keybindings;
            Player = player;
            InframeAvatar = inframeAvatar;
        }
        
        public virtual void Initialize()
        {
            // _playerService.LevelInitialized.Subscribe(_ => OnLevelInitialized()).AddTo(Disposables);
            // _playerService.LevelDisposed.Subscribe(_ => OnLevelDisposed()).AddTo(Disposables);
            _playerService.LevelStarted.Subscribe(_ => OnLevelStarted()).AddTo(Disposables);
            _playerService.LevelStopped.Subscribe(_ => OnLevelStopped()).AddTo(Disposables);
            _playerService.LevelSimulated.Subscribe(OnLevelSimulated).AddTo(Disposables);
            
            Keybindings.SubscribeInteract(InteractOnPerformed).AddTo(Disposables);
            Keybindings.SubscribeSpace(SpaceOnPerformed).AddTo(Disposables);
            Keybindings.SubscribeShift(SprintOnPerformed).AddTo(Disposables);

            // TODO temporary, see KeybindingsService's virtual input layer. An on-screen button has
            // no InputAction behind it, so it cannot produce a CallbackContext - the struct is
            // ignored by every implementation, so default stands in for it.
            Keybindings.VirtualSpace.Subscribe(_ => SpaceOnPerformed(default)).AddTo(Disposables);
        }
        public void Dispose()
        {
            Disposables.Dispose();
        }

        protected virtual bool AllowInput => _playerService.AllowInput;
        protected bool IsLevelStarted => _playerService.IsStarted;

        protected abstract void OnLevelStarted();
        protected abstract void OnLevelStopped();
        protected abstract void OnLevelSimulated(bool frameChanged);

        private void InteractOnPerformed(InputAction.CallbackContext ctx)
        {
            if (!AllowInput) return;
            InteractOnPerformedImpl(ctx);
        }
        private void SpaceOnPerformed(InputAction.CallbackContext ctx)
        {
            if (!AllowInput) return;
            SpaceOnPerformedImpl(ctx);
        }
        private void SprintOnPerformed(InputAction.CallbackContext ctx)
        {
            if (!AllowInput) return;
            SprintOnPerformedImpl(ctx);
        }

        protected abstract void InteractOnPerformedImpl(InputAction.CallbackContext ctx);
        protected abstract void SpaceOnPerformedImpl(InputAction.CallbackContext ctx);
        protected abstract void SprintOnPerformedImpl(InputAction.CallbackContext ctx);

        protected float2 GetDirection() => AllowInput ? Keybindings.MoveDirection : float2.zero;
        protected float2 ClampToCameraView(float2 position, float radius)
        {
            var cameraTransform = Player.LevelFrameState.FrameInstances.CameraTransform;
            return CollisionUtils.ClampCircleInRect(position, radius, cameraTransform);
        }
    }
}