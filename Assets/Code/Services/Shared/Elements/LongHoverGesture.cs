using System;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // The hover twin of LongPressGesture, a separate type because THE RULES INVERT: PointerEnter arms,
    // PointerLeave and PointerDown CANCEL, movement means nothing; touch refuses to arm (a touch-down raises
    // PointerEnter). ONE scheduled item per element, re-armed: pooled rows would pile up paused items.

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
