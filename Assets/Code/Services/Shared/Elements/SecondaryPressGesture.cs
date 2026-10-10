using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // A secondary-button click: the fast way to open the context menu (LongPressGesture is the other).
    // Register per element, not per bind. Who OWNS the press is EditorInputRoles' question. Button 1 is
    // tracked via PointerDown/Up, not ContextClickEvent (unreliable across runtime panels).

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