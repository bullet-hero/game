using System;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // A mouse resting on a hint button opens its tooltip. It is the hover twin of
    // Services.GameEditor's LongPressGesture, and it is a separate type rather than a flag on that
    // one because THE RULES INVERT - copying it and adding a mode would have carried the wrong
    // half across:
    //
    //   - LongPressGesture arms on PointerDown; this arms on PointerEnter.
    //   - There, PointerLeave is deliberately NOT a cancel (an ancestor taking pointer capture
    //     makes a perfectly still finger emit one). Here PointerLeave IS the cancel - that is the
    //     definition of a hover ending.
    //   - There, PointerDown arms. Here it CANCELS: the click path takes over, and letting both
    //     run opens the tooltip and immediately reopens it.
    //   - There, movement past a threshold cancels. Here a mouse wandering inside the button is
    //     still hovering, so movement means nothing.
    //
    // Touch refuses to arm at all. UI Toolkit raises PointerEnter on a touch pointer-down, so
    // without the check a finger would open the tooltip on touch-down and the click that follows
    // would close and reopen it. A finger has no hover; there the click IS the whole interaction.
    // That is the same table EditorInputRoles.ResolveHold fills in from the opposite side.
    //
    // The one rule that DOES carry over is the scheduler trick, and it is not optional: ONE
    // scheduled item per element, re-armed via ExecuteLater rather than replaced. Hint buttons live
    // in pooled ListView rows, and a paused item stays registered with the panel's scheduler, so a
    // fresh item per hover would pile up on a row that is rebound thousands of times a session.
    //
    // Not IDisposable, unlike its sibling: every callback here sits on the element that OWNS this
    // gesture, so it is collected with that element and there is nothing to unregister. The
    // DetachFromPanel cancel is what covers a row recycled mid-hover.

    /// <summary>
    /// Fires <paramref name="onLongHover"/> once when a non-touch pointer rests on an element.
    /// Constructed by the element itself, for the element's whole life.
    /// </summary>
    public sealed class LongHoverGesture
    {
        private readonly VisualElement _target;
        private readonly Action _onLongHover;
        private readonly long _delayMs;

        private IVisualElementScheduledItem _pending;
        private bool _armed;

        public LongHoverGesture(VisualElement target, float delaySeconds, Action onLongHover)
        {
            _target = target;
            _onLongHover = onLongHover;
            _delayMs = (long)(delaySeconds * 1000f);

            _target.RegisterCallback<PointerEnterEvent>(OnPointerEnter);
            _target.RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
            _target.RegisterCallback<PointerDownEvent>(OnPointerDown);
            _target.RegisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
        }

        private void OnPointerEnter(PointerEnterEvent evt)
        {
            if (evt.pointerType == PointerType.touch) return;

            _armed = true;
            if (_pending == null) _pending = _target.schedule.Execute(Fire).StartingIn(_delayMs);
            else _pending.ExecuteLater(_delayMs);
        }

        private void OnPointerLeave(PointerLeaveEvent evt) => Cancel();
        private void OnPointerDown(PointerDownEvent evt) => Cancel();
        private void OnDetachFromPanel(DetachFromPanelEvent evt) => Cancel();

        private void Fire()
        {
            if (!_armed) return; // a cancelled item can still be mid-flight for this frame's tick
            Cancel();
            _onLongHover();
        }

        private void Cancel()
        {
            _armed = false;
            _pending?.Pause();
        }
    }
}
