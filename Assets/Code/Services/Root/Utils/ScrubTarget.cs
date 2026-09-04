using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    // WHY THIS EXISTS AT ALL: UI Toolkit already ships the whole drag-a-number mechanism, and the
    // fields already implement its interface - IValueField<T>, with ApplyInputDeviceDelta,
    // StartDragging and StopDragging. What it does NOT ship is a way to drive that mechanism from a
    // finger. FieldMouseDragger listens to MouseDownEvent/MouseMoveEvent/MouseUpEvent, and Unity's
    // own manual is explicit that in a runtime panel "touch, pens, or other pointing devices generate
    // other events, not mouse events" - so every numeric drag in this project was mouse-only, the
    // editor's time and speed labels included.
    //
    // So nothing here reimplements dragging. It re-plugs the existing interface into pointer events,
    // and the two type parameters (float, int) are the only reason a wrapper is needed rather than a
    // cast: IValueField<float> and IValueField<int> share no non-generic base.
    //
    // START VALUE IS CAPTURED ON START, not read per move, exactly as the mouse dragger does it: the
    // sensitivity of a drag is a function of where the value BEGAN, and recomputing it from the
    // live value makes a long drag accelerate into nonsense.

    /// <summary> One value that a pointer drag can move. </summary>
    public interface IScrubTarget
    {
        /// <summary> Begins a drag and captures the value it started from. </summary>
        void Start();

        /// <summary> Moves the value by one pointer delta, in panel points. </summary>
        void Apply(Vector2 delta);

        /// <summary> Ends the drag. </summary>
        void Stop();
    }

    /// <summary> Finds the value field a pointer landed on, and wraps it for dragging. </summary>
    public static class ScrubTargets
    {
        /// <summary> The scrub target for this element or its nearest ancestor field, or null when
        /// the pointer did not land on a numeric field at all. </summary>
        public static IScrubTarget Resolve(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
            {
                switch (e)
                {
                    case IValueField<float> field: return new ValueFieldScrub<float>(field);
                    case IValueField<int> field: return new ValueFieldScrub<int>(field);
                }
            }

            return null;
        }

        /// <summary> Wraps a value field that is not part of the visual tree as a field - the
        /// editor's time and speed labels, which are drawn by a Label and register themselves. </summary>
        public static IScrubTarget For<T>(IValueField<T> field) => new ValueFieldScrub<T>(field);

        private sealed class ValueFieldScrub<T> : IScrubTarget
        {
            private readonly IValueField<T> _field;
            private T _startValue;

            public ValueFieldScrub(IValueField<T> field) => _field = field;

            public void Start()
            {
                _startValue = _field.value;
                _field.StartDragging();
            }

            public void Apply(Vector2 delta) => _field.ApplyInputDeviceDelta(delta, DeltaSpeed.Normal, _startValue);

            public void Stop() => _field.StopDragging();
        }
    }
}
