using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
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
    // PointerLeave is deliberately NOT a cancel, and that is the difference between this working on
    // touch and not working at all. A press that never moved can still produce a leave: the moment
    // an ancestor takes pointer capture - which a ScrollView does on the first touch, to scroll -
    // UI Toolkit recomputes enter/leave around the capturing element and the row underneath the
    // finger gets a PointerLeaveEvent while the finger is sitting perfectly still on it. Movement,
    // pointer-up and losing our OWN capture already cover every legitimate cancel.
    //
    // Firing does NOT consume the press. The click that is still coming (UI Toolkit raises one
    // regardless of how long the button was held) is left to run, and in the hierarchy that is the
    // point: the TreeView's own click is what SELECTS the row, while this only turns the mode on.
    // Selecting here as well would fight it - the mode is active by then, so the click that follows
    // would toggle straight back off whatever this had added.

    /// <summary>
    /// Fires <paramref name="onLongPress"/> once when a pointer is held on an element without
    /// moving. Register per element, not per bind - the callbacks are permanent.
    /// </summary>
    public sealed class LongPressGesture : IDisposable
    {
        // A plain class-list entry matched by no stylesheet, the same shape `safe-area-bleed` has.
        // TooltipRouter reads it to stay out of the way: it raises a tooltip on a long press for
        // touch, where there is no hover to raise one, and an element that already answers a hold
        // with something of its own must keep answering with that. The gesture ALWAYS wins - the
        // tooltip is what gives way - which is why the marker is applied here, by the gesture
        // itself, rather than listed anywhere a new caller would have to remember to update.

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

        // The press position is handed to the callback because a hold opens a context menu now, and
        // a menu opens where it was asked for. It is the DOWN position rather than a live one: the
        // gesture is defined by not having moved, so the two agree to within the threshold anyway,
        // and this one is available without listening for moves the callback does not need.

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

        // A second finger is a multi-touch gesture, never a hold, and until it was tracked by id this
        // gesture had no way to tell: the second press re-armed the timer and moved the anchor onto
        // ITSELF, so a menu could open at a finger the author never held still. Cancelling instead of
        // re-arming is the same call the viewport makes on its second pointer.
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

            // ONE scheduled item for the element's whole life, re-armed rather than replaced: a
            // paused item stays registered with the panel's scheduler, and these elements are pooled
            // and long-lived (a hierarchy row is rebound thousands of times per session), so a fresh
            // item per press would pile up paused items on it for good.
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
