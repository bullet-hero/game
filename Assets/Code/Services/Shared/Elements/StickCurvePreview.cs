using BH.Core.Utils;
using BH.Services.Shared.Controls;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // WHAT A DEAD ZONE AND A RESPONSE CURVE DO, DRAWN INSTEAD OF DESCRIBED. Two sliders of numbers
    // between 0 and 3 say nothing to a player until they have played with them; a graph of how far the
    // avatar is pushed for how far the stick is pushed says it at once - the flat start is the dead
    // zone, the bend is the curve, and the dim diagonal is "exactly what the stick reports".
    //
    // IT DRAWS THE DRIVERS' OWN MATH (CursorResolver.ApplyDeadZone, then
    // ControlInputMath.ApplyResponseCurve), sampled along one axis, never a restatement of it - so the
    // picture cannot drift from what the gamepad driver actually does. A device with no curve passes 1,
    // which is the identity.

    /// <summary> Graph of stick deflection in against steering out, for a dead zone and a curve. </summary>
    [UxmlElement("StickCurvePreview")]
    public partial class StickCurvePreview : VisualElement
    {
        public const string UssClassName = "stick-curve-preview";

        private const int Samples = 48;

        private float _deadZone;
        private float _curve = 1f;

        public StickCurvePreview()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary> Redraws for a new dead zone and response curve (1 = linear). </summary>
        public void Set(float deadZone, float curve)
        {
            if (Mathf.Approximately(deadZone, _deadZone) && Mathf.Approximately(curve, _curve)) return;

            _deadZone = deadZone;
            _curve = curve;
            MarkDirtyRepaint();
        }

        /// <summary> Steering output for a deflection in [0, 1] - the same pipeline the driver runs. </summary>
        public static float Evaluate(float input, float deadZone, float curve)
        {
            var value = CursorResolver.ApplyDeadZone(new float2(input, 0f), deadZone);
            value = ControlInputMath.ApplyResponseCurve(value, curve);
            return math.saturate(value.x);
        }

        private void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            var painter = context.painter2D;
            var dim = resolvedStyle.borderLeftColor;
            var accent = resolvedStyle.color;

            Vector2 Point(float x, float y) => new(rect.x + x * rect.width, rect.y + (1f - y) * rect.height);

            // The dead zone as a shaded band: the part of the stick's travel that does nothing.
            if (_deadZone > 0f)
            {
                painter.fillColor = new Color(dim.r, dim.g, dim.b, dim.a * 0.35f);
                painter.BeginPath();
                painter.MoveTo(Point(0f, 0f));
                painter.LineTo(Point(_deadZone, 0f));
                painter.LineTo(Point(_deadZone, 1f));
                painter.LineTo(Point(0f, 1f));
                painter.ClosePath();
                painter.Fill();
            }

            painter.strokeColor = dim;
            painter.lineWidth = 2f;
            painter.BeginPath();
            painter.MoveTo(Point(0f, 0f));
            painter.LineTo(Point(1f, 1f));
            painter.Stroke();

            painter.strokeColor = accent;
            painter.lineWidth = 4f;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            for (var i = 0; i <= Samples; i++)
            {
                var x = i / (float)Samples;
                var point = Point(x, Evaluate(x, _deadZone, _curve));
                if (i == 0) painter.MoveTo(point);
                else painter.LineTo(point);
            }

            painter.Stroke();
        }
    }
}
