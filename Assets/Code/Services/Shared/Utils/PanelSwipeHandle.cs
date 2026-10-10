using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Utils
{
    // A press is BOTH a click and a swipe until the threshold proves otherwise. THIS TYPE OWNS THE POINTER:
    // the element must carry no Clickable (BindHandle removes it), or the double capture raises
    // PointerCaptureOutEvent. Deltas are TOTAL travel since the press. Docs/Editor/PANELS.md

    /// <summary>
    /// The press gesture on a panel's handle: a click that toggles, or a swipe that reports its total travel
    /// on one axis. Register once per element; it must carry no <see cref="Clickable"/> of its own.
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

        // Capture lost mid-gesture: a drag settles as a release does, a press that never moved is CANCELLED
        // (a click would act on an unfinished gesture). A capture-out that leaves the capture with US is no
        // loss.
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