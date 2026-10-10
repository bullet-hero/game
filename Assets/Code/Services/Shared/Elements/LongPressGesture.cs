using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // Hold still to enter multi-select (touch twin of Ctrl-click): a one-shot schedule armed on pointer-down.
    // PointerLeave is NOT a cancel: an ancestor taking capture (a ScrollView on first touch) makes a still
    // finger emit one. Firing does NOT consume the press: the click that follows must still SELECT the row.

    /// <summary>
    /// Fires <paramref name="onLongPress"/> once when a pointer is held on an element without
    /// moving. Register per element, not per bind - the callbacks are permanent.
    /// </summary>
    public sealed class LongPressGesture : IDisposable
    {
        // Class-list marker matched by no stylesheet: TooltipRouter reads it to stay out of the way. The
        // gesture ALWAYS wins, so the gesture applies it itself.

        /// <summary> Marks an element whose long press is already spoken for. </summary>
        public const string PressTakenUssClassName = "tooltip-press-taken";

        private readonly VisualElement _target;
        private readonly Action<Vector2> _onLongPress;
        private readonly float _moveThreshold;
        private readonly long _delayMs;

        private IVisualElementScheduledItem _pending;
        private bool _armed;
        private int _pointerId = -1;
        private Vector2 _downPosition;

        // The press position goes to the callback because a hold opens a context menu where it was asked; it
        // is the DOWN position (the gesture is defined by not having moved).

        public LongPressGesture(VisualElement target, float delaySeconds, float moveThreshold,
            Action<Vector2> onLongPress)
        {
            _target = target;
            _onLongPress = onLongPress;
            _moveThreshold = moveThreshold;
            _delayMs = (long)(delaySeconds * 1000f);

            _target.AddToClassList(PressTakenUssClassName);

            // TrickleDown, so the gesture is armed before any handler further down decides to stop
            // propagation - TimelineItemsDrawer's clip drag does exactly that.
            _target.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _target.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            _target.RegisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            _target.RegisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
        }

        public void Dispose()
        {
            Cancel();
            _target.RemoveFromClassList(PressTakenUssClassName);
            _target.UnregisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _target.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            _target.UnregisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            _target.UnregisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
        }

        // A second finger is multi-touch, never a hold: cancel instead of re-arming (the viewport does the
        // same).
        private void OnPointerDown(PointerDownEvent evt)
        {
            if (_armed)
            {
                Cancel();
                return;
            }

            _armed = true;
            _pointerId = evt.pointerId;
            _downPosition = evt.position;

            // ONE scheduled item for the element's life, re-armed rather than replaced: a paused item stays
            // registered with the scheduler and these rows are pooled.
            if (_pending == null) _pending = _target.schedule.Execute(Fire).StartingIn(_delayMs);
            else _pending.ExecuteLater(_delayMs);
        }
        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (!_armed || evt.pointerId != _pointerId) return;
            if ((((Vector2)evt.position) - _downPosition).sqrMagnitude < _moveThreshold * _moveThreshold) return;
            Cancel();
        }
        private void OnPointerUp(PointerUpEvent evt) => Cancel();
        private void OnPointerCaptureOut(PointerCaptureOutEvent evt) => Cancel();

        private void Fire()
        {
            if (!_armed) return; // a cancelled item can still be mid-flight for this frame's tick
            var position = _downPosition;
            Cancel();
            _onLongPress(position);
        }
        private void Cancel()
        {
            _armed = false;
            _pointerId = -1;
            _pending?.Pause();
        }
    }
}
