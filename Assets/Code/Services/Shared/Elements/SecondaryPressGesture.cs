using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // A click of the secondary (right) button on one element - the FAST way to "open the context menu
    // here". LongPressGesture is the other way in, and it is no longer the touch-only one: a hold now
    // opens the same menu on every pointer, so on a mouse the two are alternatives rather than one per
    // device. Register per element, not per bind; the callbacks are permanent.
    //
    // WHO OWNS THE PRESS is still the editor's own question, answered by its EditorInputRoles table;
    // this gesture only reports that one happened, which is what let it move down here beside
    // LongHoverGesture when the level browser needed the same pair. The button number is a private
    // const rather than a read of that table: the table lives above this assembly now, and a pointer
    // button number is a fact about the engine rather than a rule about the editor.
    //
    // Right-click detection deliberately does NOT use ContextClickEvent (the MouseEventBase family):
    // that event is unreliable and inconsistent across runtime UI Toolkit panels. PointerDownEvent/
    // PointerUpEvent - the same family every other gesture in this folder is built on - fire reliably
    // for every button, so button 1 is tracked exactly the way button 0 is tracked for a click: down
    // starts tracking, up within a small distance is a click rather than a drag.
    //
    // The threshold is what keeps this off a drag that happened to use the secondary button, and it is
    // measured in panel coordinates like every other gesture threshold here, so it means the same
    // distance regardless of what the element itself is scrolled or scaled to.

    /// <summary>
    /// Fires <paramref name="onSecondaryPress"/> once per completed right-button click on an element.
    /// </summary>
    public sealed class SecondaryPressGesture : IDisposable
    {
        /// <summary>The engine's own number for the right pointer button.</summary>
        private const int RightButton = 1;

        private readonly VisualElement _target;
        private readonly Action<PointerUpEvent> _onSecondaryPress;
        private readonly float _moveThreshold;

        private int _pointerId = -1;
        private Vector2 _downPosition;

        public SecondaryPressGesture(VisualElement target, float moveThreshold,
            Action<PointerUpEvent> onSecondaryPress)
        {
            _target = target;
            _onSecondaryPress = onSecondaryPress;
            _moveThreshold = moveThreshold;

            _target.RegisterCallback<PointerDownEvent>(OnPointerDown);
            _target.RegisterCallback<PointerUpEvent>(OnPointerUp);
        }

        public void Dispose()
        {
            _target.UnregisterCallback<PointerDownEvent>(OnPointerDown);
            _target.UnregisterCallback<PointerUpEvent>(OnPointerUp);
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != RightButton) return;
            if (_pointerId != -1) return; // already tracking one, and every mouse button shares an id

            _pointerId = evt.pointerId;
            _downPosition = evt.position;
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != _pointerId) return;
            _pointerId = -1;

            var moved = ((Vector2)evt.position - _downPosition).sqrMagnitude;
            if (moved > _moveThreshold * _moveThreshold) return; // dragged, not a click

            _onSecondaryPress(evt);
        }
    }
}