using System;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // TWO NUMBERS THAT ARE ONE POINT, edited as one. A finger offset and an overlay's anchor are
    // positions, and two sliders ask the player to think in axes about something they see as a place.
    // The pad is a second face beside the fields it mirrors, never a replacement: the owner writes the
    // picked point through those fields, so their binding stays the one writer and their numbers stay
    // there for anyone who wants an exact value.
    //
    // Y IS UP inside the pad, the convention of every coordinate it has been given so far (a level's
    // alignment, the touch offset) - UI Toolkit's own y runs down, and the flip lives here once.

    /// <summary> A square that picks a 2D point by dragging a knob inside it. </summary>
    [UxmlElement("XYPad")]
    public partial class XYPad : VisualElement
    {
        public const string UssClassName = "xy-pad";
        public const string KnobUssClassName = "xy-pad__knob";

        private readonly VisualElement _knob;
        private readonly Subject<Vector2> _changed = new();
        private Vector2 _value;
        private int _pointerId = -1;

        /// <summary> Bottom-left corner of the range. </summary>
        [UxmlAttribute] public Vector2 Min { get; set; } = new(-1f, -1f);

        /// <summary> Top-right corner of the range. </summary>
        [UxmlAttribute] public Vector2 Max { get; set; } = new(1f, 1f);

        /// <summary> Fires on every drag step with the new point, already clamped. </summary>
        public IObservable<Vector2> Changed => _changed;

        public Vector2 Value => _value;

        public XYPad()
        {
            AddToClassList(UssClassName);

            _knob = new VisualElement { pickingMode = PickingMode.Ignore };
            _knob.AddToClassList(KnobUssClassName);
            Add(_knob);

            generateVisualContent += DrawCrosshair;
            RegisterCallback<GeometryChangedEvent>(_ => PlaceKnob());
            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => _pointerId = -1);
        }

        /// <summary> Moves the knob without raising <see cref="Changed"/>. </summary>
        public void SetValueWithoutNotify(Vector2 value)
        {
            _value = Clamp(value);
            PlaceKnob();
        }

        private Vector2 Clamp(Vector2 value) => new(
            Mathf.Clamp(value.x, Mathf.Min(Min.x, Max.x), Mathf.Max(Min.x, Max.x)),
            Mathf.Clamp(value.y, Mathf.Min(Min.y, Max.y), Mathf.Max(Min.y, Max.y)));

        private void OnPointerDown(PointerDownEvent e)
        {
            if (!enabledInHierarchy) return;

            _pointerId = e.pointerId;
            this.CapturePointer(e.pointerId);
            Pick(e.localPosition);
            e.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent e)
        {
            if (e.pointerId != _pointerId || !this.HasPointerCapture(e.pointerId)) return;

            Pick(e.localPosition);
            e.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent e)
        {
            if (e.pointerId != _pointerId) return;

            if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
            _pointerId = -1;
            e.StopPropagation();
        }

        private void Pick(Vector2 local)
        {
            var rect = contentRect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            var fx = Mathf.Clamp01((local.x - rect.x) / rect.width);
            var fy = 1f - Mathf.Clamp01((local.y - rect.y) / rect.height);

            _value = Clamp(new Vector2(Mathf.Lerp(Min.x, Max.x, fx), Mathf.Lerp(Min.y, Max.y, fy)));
            PlaceKnob();
            _changed.OnNext(_value);
        }

        private void PlaceKnob()
        {
            var fx = Mathf.Approximately(Max.x, Min.x) ? 0.5f : Mathf.InverseLerp(Min.x, Max.x, _value.x);
            var fy = Mathf.Approximately(Max.y, Min.y) ? 0.5f : Mathf.InverseLerp(Min.y, Max.y, _value.y);

            _knob.style.left = Length.Percent(fx * 100f);
            _knob.style.top = Length.Percent((1f - fy) * 100f);
        }

        // The zero lines, so "no offset" is a place the eye can find rather than a number.
        private void DrawCrosshair(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            var zx = Mathf.Approximately(Max.x, Min.x) ? 0.5f : Mathf.InverseLerp(Min.x, Max.x, 0f);
            var zy = Mathf.Approximately(Max.y, Min.y) ? 0.5f : 1f - Mathf.InverseLerp(Min.y, Max.y, 0f);

            var painter = context.painter2D;
            painter.strokeColor = resolvedStyle.borderLeftColor;
            painter.lineWidth = 2f;

            painter.BeginPath();
            painter.MoveTo(new Vector2(rect.x + rect.width * zx, rect.y));
            painter.LineTo(new Vector2(rect.x + rect.width * zx, rect.yMax));
            painter.MoveTo(new Vector2(rect.x, rect.y + rect.height * zy));
            painter.LineTo(new Vector2(rect.xMax, rect.y + rect.height * zy));
            painter.Stroke();
        }
    }
}
