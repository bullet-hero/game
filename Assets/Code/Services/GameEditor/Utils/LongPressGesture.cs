using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // The touch counterpart of Ctrl-clicking: hold an item still for a moment and the editor
    // enters multi-select mode with that item added. Built on the same scheduler trick as the only
    // other hold gesture in this folder (BaseTimelineView's focus marker) - a one-shot
    // schedule.Execute(...).StartingIn(delay) armed on pointer-down and cancelled by anything that
    // proves the press was not a hold.
    //
    // Movement cancels it, and the threshold is what keeps a hold distinct from a drag: a finger is
    // never perfectly still, so a zero-tolerance cancel would make the gesture unreachable on
    // touch, while no cancel at all would fire it in the middle of dragging a clip.
    //
    // Firing does NOT consume the press by itself. The caller decides what to do with the click
    // that is still coming (UI Toolkit raises ClickEvent regardless of how long the button was
    // held), because the two hosts differ: a hierarchy row suppresses it, a timeline clip has a
    // second, view-level click path to suppress as well.

    /// <summary>
    /// Fires <paramref name="onLongPress"/> once when a pointer is held on an element without
    /// moving. Register per element, not per bind - the callbacks are permanent.
    /// </summary>
    public sealed class LongPressGesture : IDisposable
    {
        private readonly VisualElement _target;
        private readonly Action _onLongPress;
        private readonly float _moveThreshold;
        private readonly long _delayMs;

        private IVisualElementScheduledItem _pending;
        private Vector2 _downPosition;

        /// <summary> True from the moment the gesture fired until the next pointer-down. </summary>
        public bool Fired { get; private set; }

        public LongPressGesture(VisualElement target, float delaySeconds, float moveThreshold, Action onLongPress)
        {
            _target = target;
            _onLongPress = onLongPress;
            _moveThreshold = moveThreshold;
            _delayMs = (long)(delaySeconds * 1000f);

            // TrickleDown, so the gesture is armed before any handler further down decides to stop
            // propagation - TimelineItemsDrawer's clip drag does exactly that.
            _target.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _target.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            _target.RegisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            _target.RegisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
            _target.RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
        }

        public void Dispose()
        {
            Cancel();
            _target.UnregisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _target.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            _target.UnregisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            _target.UnregisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
            _target.UnregisterCallback<PointerLeaveEvent>(OnPointerLeave);
        }

        /// <summary> Clears <see cref="Fired"/> once the caller has acted on it. </summary>
        public bool ConsumeFired()
        {
            if (!Fired) return false;
            Fired = false;
            return true;
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            Fired = false;
            _downPosition = evt.position;

            Cancel();
            _pending = _target.schedule.Execute(Fire).StartingIn(_delayMs);
        }
        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (_pending == null) return;
            if ((((Vector2)evt.position) - _downPosition).sqrMagnitude < _moveThreshold * _moveThreshold) return;
            Cancel();
        }
        private void OnPointerUp(PointerUpEvent evt) => Cancel();
        private void OnPointerCaptureOut(PointerCaptureOutEvent evt) => Cancel();
        private void OnPointerLeave(PointerLeaveEvent evt) => Cancel();

        private void Fire()
        {
            Cancel();
            Fired = true;
            _onLongPress();
        }
        private void Cancel()
        {
            _pending?.Pause();
            _pending = null;
        }
    }
}
