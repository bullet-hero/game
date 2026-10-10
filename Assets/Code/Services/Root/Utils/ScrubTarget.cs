using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    // Re-plugs UI Toolkit's IValueField<T> drag interface into pointer events (float and int share no base).
    // Only Label-drawn readouts register here; nothing is discovered - a by-type walk also dragged every
    // Slider (Docs/Issues/TEXT_INPUT_HISTORY.md section 9). The start value is captured on start.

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

    /// <summary> Wraps a registered value field so a pointer drag can move it. </summary>
    public static class ScrubTargets
    {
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