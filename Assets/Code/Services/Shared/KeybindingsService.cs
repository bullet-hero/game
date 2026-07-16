using System;
using BH.Services.Shared.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

using Handler = System.Action<UnityEngine.InputSystem.InputAction.CallbackContext>;

namespace BH.Services.Shared
{
    public class KeybindingsService : IDisposable
    {
        public readonly InputAction MoveAction = InputSystem.actions.FindAction("Move");
        public readonly InputAction LookAction = InputSystem.actions.FindAction("Look");
        public readonly InputAction ActionAction = InputSystem.actions.FindAction("Action");
        public readonly InputAction InteractAction = InputSystem.actions.FindAction("Interact");
        public readonly InputAction SpaceAction = InputSystem.actions.FindAction("Space");
        public readonly InputAction PreviousAction = InputSystem.actions.FindAction("Previous");
        public readonly InputAction NextAction = InputSystem.actions.FindAction("Next");
        public readonly InputAction ShiftAction = InputSystem.actions.FindAction("Shift");
        public readonly InputAction ControlAction = InputSystem.actions.FindAction("Control");
        public readonly InputAction DeleteAction = InputSystem.actions.FindAction("Delete");
        
        public readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");

        private readonly CompositeDisposable _disposables = new(4);
        
        public void Dispose()
        {
            _disposables.Dispose();
        }
        
        public Vector2 MoveDirection => MoveAction.ReadValue<Vector2>().normalized;
        public Vector2 LookDirection => LookAction.ReadValue<Vector2>().normalized;

        public IDisposable SubscribeMove(Handler handler) => SubscribeImpl(MoveAction, handler);
        public IDisposable SubscribeLook(Handler handler) => SubscribeImpl(LookAction, handler);
        public IDisposable SubscribeAction(Handler handler) => SubscribeImpl(ActionAction, handler);
        public IDisposable SubscribeInteract(Handler handler) => SubscribeImpl(InteractAction, handler);
        public IDisposable SubscribeSpace(Handler handler) => SubscribeImpl(SpaceAction, handler);
        public IDisposable SubscribePrevious(Handler handler) => SubscribeImpl(PreviousAction, handler);
        public IDisposable SubscribeNext(Handler handler) => SubscribeImpl(NextAction, handler);
        public IDisposable SubscribeShift(Handler handler) => SubscribeImpl(ShiftAction, handler);
        public IDisposable SubscribeControl(Handler handler) => SubscribeImpl(ControlAction, handler);
        public IDisposable SubscribeDelete(Handler handler) => SubscribeImpl(DeleteAction, handler);
        
        public IDisposable SubscribeCancel(Handler handler) => SubscribeImpl(CancelAction, handler);
        
        private IDisposable SubscribeImpl(InputAction action, Handler handler)
        {
            var disposableImpl = action.SubscribePerformed(handler);
            _disposables.Add(disposableImpl);

            var disposable = Disposable.Create(() =>
                { _disposables.Remove(disposableImpl); });
            
            return disposable;
        }
    }
}