using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    // WHY THIS EXISTS AT ALL: UI Toolkit already ships the whole drag-a-number mechanism, and the
    // fields already implement its interface - IValueField<T>, with ApplyInputDeviceDelta,
    // StartDragging and StopDragging. Nothing here reimplements dragging; it re-plugs that interface
    // into pointer events, and the two type parameters (float, int) are the only reason a wrapper is
    // needed rather than a cast: IValueField<float> and IValueField<int> share no non-generic base.
    //
    // WHAT IT IS FOR IS NARROW, and it used to be much wider. There is no "find the field this
    // pointer landed on" here any more: `FieldMouseDragger` turned out to be pointer-driven on this
    // Editor rather than mouse-driven as its name says, so every FloatField and IntegerField already
    // drags from a finger on its own and resolving them here only dragged them twice - and the same
    // walk, matching on IValueField<T>, swept in every Slider, whose bounded range this drag math is
    // wrong for by orders of magnitude. TEXT_INPUT_HISTORY.md §9 and §9.1 are the record.
    //
    // What is left is the two readouts the project draws with a Label, which UI Toolkit cannot know
    // are fields at all. They hand themselves in by registration; nothing is discovered.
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