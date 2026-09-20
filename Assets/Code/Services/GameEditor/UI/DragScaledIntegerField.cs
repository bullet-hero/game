using BH.Services.Shared.Utils;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.UI
{
    // UI TOOLKIT'S OWN DRAG MATH IS WRONG FOR A SMALL RANGE, and it cannot be configured: an
    // IntegerField's label dragger asks UIUtils.CalculateIntDragSensitivity for a step per point,
    // and that answer bottoms out at 1 for every value small enough to matter - so Layer, whose
    // whole authored range is a few dozen numbers wide in practice, moved one whole draw-order band
    // per pixel of travel and could not be landed on a chosen number at all.
    //
    // WHY IT RE-IMPLEMENTS THE INTERFACE RATHER THAN OVERRIDING A METHOD: the delta is applied by
    // IntegerField's own private input element, which nothing derived can reach. FieldMouseDragger
    // holds its target as an IValueField<int>, so re-declaring that interface here re-maps it onto
    // these members - the dragger calls this file instead, on a mouse and on a finger alike (see
    // ScrubTarget's header: the dragger turned out to be pointer-driven).
    //
    // THE REMAINDER IS WHAT MAKES A SCALE BELOW 1 WORK AT ALL. Unity rounds each move's step
    // independently, so scaling the delta would round a slow drag's every move to zero and a fast
    // one's to two. The travel is accumulated in points instead and the value is derived from the
    // TOTAL, which also makes the drag reversible: walking the pointer back lands on the number it
    // started from rather than on wherever the rounding drifted to.

    /// <summary> An IntegerField whose label drag covers <see cref="DragScale"/> of the usual
    /// distance per point - for a field whose whole range is narrower than a screen. </summary>
    [UxmlElement("DragScaledIntegerField")]
    public partial class DragScaledIntegerField : IntegerField, IValueField<int>
    {
        /// <summary> Units per point of pointer travel, as a fraction of UI Toolkit's own step.
        /// 1 is stock; Layer uses about a third. </summary>
        [UxmlAttribute("drag-scale")]
        public float DragScale { get; set; } = 1f;

        private float _points;

        public new void StartDragging()
        {
            _points = 0f;
            base.StartDragging();
        }

        public new void StopDragging()
        {
            _points = 0f;
            base.StopDragging();
        }

        public override void ApplyInputDeviceDelta(Vector3 delta, DeltaSpeed speed, int startValue)
        {
            var acceleration = UIUtils.Acceleration(speed == DeltaSpeed.Fast, speed == DeltaSpeed.Slow);
            _points += UIUtils.NiceDelta(delta, acceleration) * Mathf.Max(DragScale, 0f);

            // The step Unity would have used, kept rather than replaced: it is what makes a large
            // number drag at a usable rate, and the scale above is a multiplier on it and not a
            // substitute for it.
            var sensitivity = UIUtils.CalculateIntDragSensitivity(startValue);
            var moved = (long)(_points * sensitivity);

            value = UIUtils.ClampToInt(startValue + moved);
        }
    }
}