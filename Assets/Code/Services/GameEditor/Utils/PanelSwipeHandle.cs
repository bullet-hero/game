using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // A press on this handle is BOTH gestures until it proves otherwise, and the threshold is the
    // only thing that separates them: under it the press is a click that toggles the panel, over it
    // the press is a swipe.
    //
    // THIS TYPE OWNS THE POINTER OUTRIGHT, and the element it is given must have no `Clickable` on
    // it (`EditorPanelsService.BindHandle` removes the Button's own). Sharing the pointer with that
    // manipulator is what broke this twice: it captures on pointer-down, so capturing a second time
    // here made UI Toolkit announce the first capture as lost - a `PointerCaptureOutEvent` one
    // event after the press, correctly read as "someone took this from me", after which every move
    // was ignored and the handle could be clicked but never dragged. It also releases on
    // pointer-up BEFORE a callback registered after it is reached, so the capture-out arrived while
    // the gesture was still being decided. One owner removes both questions.
    //
    // The pointer is CAPTURED rather than merely tracked, and it has to be: the handle moves with
    // the panel edge underneath the finger, so without capture the element slides out from under
    // the pointer on the first move and every event after it lands on whatever is now there.
    //
    // Deltas are measured against the press position and reported ABSOLUTELY (total travel since
    // the press), never as per-move increments. The panel's width is clamped at both ends, so
    // accumulating increments would let a drag that ran past a limit and came back leave the panel
    // somewhere the finger no longer is.

    /// <summary>
    /// The press gesture on a panel's handle: a click that toggles, or a swipe that reports its
    /// total travel along one axis. Register once per element - the callbacks are permanent, and
    /// the element must carry no <see cref="Clickable"/> of its own.
    /// </summary>
    public sealed class PanelSwipeHandle : IDisposable
    {
        /// <summary> Travel that turns a press into a swipe, in panel points. </summary>
        public const float DragThreshold = 6f;

        private readonly VisualElement _target;
        private readonly bool _horizontal;
        private readonly Action _onClick;
        private readonly Action _onPress;
        private readonly Action<float> _onDrag;
        private readonly Action _onRelease;

        private int _pointerId = -1;
        private Vector2 _downPosition;
        private bool _dragging;

        public PanelSwipeHandle(VisualElement target, bool horizontal,
            Action onClick, Action onPress, Action<float> onDrag, Action onRelease)
        {
            _target = target;
            _horizontal = horizontal;
            _onClick = onClick;
            _onPress = onPress;
            _onDrag = onDrag;
            _onRelease = onRelease;

            _target.RegisterCallback<PointerDownEvent>(OnPointerDown);
            _target.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _target.RegisterCallback<PointerUpEvent>(OnPointerUp);
            _target.RegisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);

            // Nothing raises a ClickEvent on this element any more, since the manipulator that used
            // to is gone. One arriving anyway would be a second answer to a press this type has
            // already answered, so it is swallowed rather than acted on.
            _target.RegisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
        }

        public void Dispose()
        {
            _target.UnregisterCallback<PointerDownEvent>(OnPointerDown);
            _target.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
            _target.UnregisterCallback<PointerUpEvent>(OnPointerUp);
            _target.UnregisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
            _target.UnregisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (_pointerId != -1) return; // a second finger is not part of this gesture

            _pointerId = evt.pointerId;
            _downPosition = evt.position;
            _dragging = false;

            _target.CapturePointer(evt.pointerId);
            _onPress?.Invoke();
            evt.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != _pointerId) return;

            var delta = (Vector2)evt.position - _downPosition;
            var travel = _horizontal ? delta.x : delta.y;

            if (!_dragging)
            {
                // Measured on BOTH axes: a press that wandered off the handle's own axis is still a
                // drag rather than a click, and treating it as a click would toggle the panel on a
                // gesture the author aimed somewhere else.
                if (delta.sqrMagnitude < DragThreshold * DragThreshold) return;
                _dragging = true;
            }

            _onDrag?.Invoke(travel);
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != _pointerId) return;

            var pointerId = _pointerId;
            End(completed: true);
            if (_target.HasPointerCapture(pointerId)) _target.ReleasePointer(pointerId);
            evt.StopPropagation();
        }

        // Capture genuinely lost mid-gesture (a panel swap, a modal taking over). A drag settles
        // exactly as a release does rather than snapping back to where it started - the author saw
        // the panel move and it stays moved - while a press that never moved is CANCELLED: it was
        // never completed, and a click is the one answer that would act on a gesture the author did
        // not finish. A capture-out that leaves the capture with US is not a loss at all and must
        // be ignored, or the very act of taking the pointer would end the gesture that just began.
        private void OnPointerCaptureOut(PointerCaptureOutEvent evt)
        {
            if (_pointerId == -1) return;
            if (_target.HasPointerCapture(_pointerId)) return;
            End(completed: false);
        }

        private void End(bool completed)
        {
            if (_pointerId == -1) return;

            var wasDragging = _dragging;
            _pointerId = -1;
            _dragging = false;

            if (wasDragging) _onRelease?.Invoke();
            else if (completed) _onClick?.Invoke();
        }

        private static void OnClick(ClickEvent evt) => evt.StopImmediatePropagation();
    }
}