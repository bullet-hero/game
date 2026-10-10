using BH.Services.Shared.Utils;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.UI
{
    // The stock label drag steps by UIUtils.CalculateIntDragSensitivity, which bottoms out at 1 for small
    // ranges, so this re-declares IValueField<int> for FieldMouseDragger and accumulates travel in points.
    // Why and how: Docs/Editor/EDITOR_VIEWS.md "Scrub fields".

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