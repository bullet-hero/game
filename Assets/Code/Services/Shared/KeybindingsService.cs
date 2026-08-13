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

        public readonly InputAction Digit1Action = InputSystem.actions.FindAction("1");
        public readonly InputAction Digit2Action = InputSystem.actions.FindAction("2");
        public readonly InputAction Digit3Action = InputSystem.actions.FindAction("3");
        public readonly InputAction Digit4Action = InputSystem.actions.FindAction("4");
        public readonly InputAction Digit5Action = InputSystem.actions.FindAction("5");
        public readonly InputAction Digit6Action = InputSystem.actions.FindAction("6");
        public readonly InputAction Digit7Action = InputSystem.actions.FindAction("7");

        private readonly CompositeDisposable _disposables = new(4);

        private readonly Subject<Unit> _virtualSpace = new();

        public void Dispose()
        {
            _disposables.Dispose();
            _virtualSpace.Dispose();
        }

        // TODO temporary. The virtual layer below exists only for the on-screen phone controls
        // (Services.Game's TouchControlsView) and is a placeholder for real mobile input: the
        // proper fix is a synthesized InputSystem device, which would need no special case here at
        // all - every SubscribeXxx/ReadValue path would simply see it. Until then this is the one
        // seam, so that nothing downstream of KeybindingsService has to know touch exists.

        /// <summary>
        /// Extra movement input merged into <see cref="MoveDirection"/>, in the same
        /// [-1, 1] per-axis space an InputAction reports. Written by on-screen controls; zero
        /// means "no virtual input", which is the state on every platform without them.
        /// </summary>
        public Vector2 VirtualMoveDirection { get; set; }

        /// <summary> Fires when an on-screen control stands in for a Space press. </summary>
        public IObservable<Unit> VirtualSpace => _virtualSpace;
        public void PressVirtualSpace() => _virtualSpace.OnNext(Unit.Default);

        public Vector2 MoveDirection => (MoveAction.ReadValue<Vector2>() + VirtualMoveDirection).normalized;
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

        public IDisposable SubscribeDigit1(Handler handler) => SubscribeImpl(Digit1Action, handler);
        public IDisposable SubscribeDigit2(Handler handler) => SubscribeImpl(Digit2Action, handler);
        public IDisposable SubscribeDigit3(Handler handler) => SubscribeImpl(Digit3Action, handler);
        public IDisposable SubscribeDigit4(Handler handler) => SubscribeImpl(Digit4Action, handler);
        public IDisposable SubscribeDigit5(Handler handler) => SubscribeImpl(Digit5Action, handler);
        public IDisposable SubscribeDigit6(Handler handler) => SubscribeImpl(Digit6Action, handler);
        public IDisposable SubscribeDigit7(Handler handler) => SubscribeImpl(Digit7Action, handler);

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