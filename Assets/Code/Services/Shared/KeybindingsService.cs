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

        // The only three actions in the asset bound through a OneModifier composite: everything else
        // here is a bare key, and Ctrl is a Button of its own that callers poll (MultiSelectModeService,
        // BaseTimelineView's wheel). That shape is right where the modifier REFINES a gesture already
        // happening; a copy shortcut has no gesture without it, so the composite does the filtering
        // and the handler never sees a bare C/V/D.
        public readonly InputAction CopyAction = InputSystem.actions.FindAction("Copy");
        public readonly InputAction PasteAction = InputSystem.actions.FindAction("Paste");
        public readonly InputAction DuplicateAction = InputSystem.actions.FindAction("Duplicate");

        // A Ctrl composite for the same reason the clipboard trio is: a bare F is a character an
        // author types into every name field on the screen. The command half takes Ctrl+Shift+P, the
        // key every editor with a command palette uses - and a second modifier because Ctrl+P is the
        // browser's print dialog on WebGL, which the editor cannot take back.
        public readonly InputAction SearchAction = InputSystem.actions.FindAction("Search");
        public readonly InputAction SearchCommandsAction = InputSystem.actions.FindAction("SearchCommands");

        // The editor's tap-tempo key. A bare key like Delete rather than a Ctrl composite: it is
        // pressed dozens of times in a row, in time with the music, and a modifier would be held
        // down through the whole run (see BeatTapService).
        public readonly InputAction BeatTapAction = InputSystem.actions.FindAction("BeatTap");

        public readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");

        public readonly InputAction Digit1Action = InputSystem.actions.FindAction("1");
        public readonly InputAction Digit2Action = InputSystem.actions.FindAction("2");
        public readonly InputAction Digit3Action = InputSystem.actions.FindAction("3");
        public readonly InputAction Digit4Action = InputSystem.actions.FindAction("4");
        public readonly InputAction Digit5Action = InputSystem.actions.FindAction("5");
        public readonly InputAction Digit6Action = InputSystem.actions.FindAction("6");
        public readonly InputAction Digit7Action = InputSystem.actions.FindAction("7");

        private readonly CompositeDisposable _disposables = new(4);

        public void Dispose()
        {
            _disposables.Dispose();
        }

        // Avatar movement and dash do NOT come from here any more - they belong to the control core
        // (Services.Shared.Controls), which owns six devices and three modes per device and hands the
        // avatar one resolved AvatarInput per frame. What is left here is UI-shaped input: Cancel,
        // Delete, the digits, and Space as the editor's play/pause. The temporary "virtual input" layer
        // that let the on-screen phone controls fake a Move/Space went with them.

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
        public IDisposable SubscribeCopy(Handler handler) => SubscribeImpl(CopyAction, handler);
        public IDisposable SubscribePaste(Handler handler) => SubscribeImpl(PasteAction, handler);
        public IDisposable SubscribeDuplicate(Handler handler) => SubscribeImpl(DuplicateAction, handler);
        public IDisposable SubscribeSearch(Handler handler) => SubscribeImpl(SearchAction, handler);
        public IDisposable SubscribeSearchCommands(Handler handler) => SubscribeImpl(SearchCommandsAction, handler);
        
        public IDisposable SubscribeBeatTap(Handler handler) => SubscribeImpl(BeatTapAction, handler);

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