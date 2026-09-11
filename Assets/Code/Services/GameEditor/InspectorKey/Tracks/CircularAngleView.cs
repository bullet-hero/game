using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Read-only square indicator: a circle outline with one or more arrows pointing at an angle,
    /// same normalized-square + Painter2D polyline pattern as EasePreviewCanvas/ShapePreviewCanvas
    /// (Assets/Code/Services/GameEditor/ViewsUnmanaged/Resources/*.cs). Not tied to
    /// InspectorKeyRotationView specifically - SetAngle takes any IFloat (Value/RandomMinMax/
    /// RandomMinMaxStep, same variants AngleUnits.Scale switches on). FloatValue draws a single
    /// arrow (its own scalar); FloatMinMax/FloatMinMaxStep draw three - Min, Max, and the value that
    /// actually rolls on this keyframe, which the CALLER resolves and hands in - so any future
    /// angle-shaped field can reuse this view as-is. Input is always RADIANS - this is a geometric indicator, unit-agnostic;
    /// display-unit conversion (see AngleUnits) is a UI-boundary concern for the caller, same as the
    /// rest of the rotation editing pipeline.
    /// </summary>
    public class CircularAngleView : VisualElement
    {
        private const int CircleSegments = 48;
        private const float ArrowHeadLength = 10f;
        private const float ArrowHeadWidth = 6f;

        private static readonly Color CircleColor = new(0.6f, 0.6f, 0.6f, 1f);
        private static readonly Color CurrentArrowColor = new(1f, 0.85f, 0.2f, 1f);
        private static readonly Color MinArrowColor = new(0.3f, 0.85f, 1f, 1f);
        private static readonly Color MaxArrowColor = new(1f, 0.35f, 0.4f, 1f);

        private float _currentRadians;
        private float _minRadians;
        private float _maxRadians;
        private bool _hasRange;

        public CircularAngleView()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
        }

        // THE THIRD ARROW IS THE ROLL, NOT THE MIDDLE OF THE BAND. The midpoint is a number the level
        // never uses: randomness here is ADDRESSED rather than drawn (root CLAUDE.md, "Randomness is
        // addressed, not drawn"), so a random keyframe has exactly one value and the editor can know
        // it. Averaging the bounds instead pointed the indicator at an angle the object is never
        // rotated to, which is worse than showing nothing.
        //
        // Resolved by the CALLER rather than here, because the key is built from things this view has
        // no business knowing - the seed, the object's effective layer, its span start. A caller that
        // cannot resolve one passes null and gets the midpoint back, which is the honest answer to
        // "somewhere in this band" when the real one is unavailable.

        /// <summary> Resolves the arrow(s) to draw from any IFloat variant and redraws - a single
        /// arrow for FloatValue, or three (Min, Max and <paramref name="resolvedRadians"/>) for
        /// FloatMinMax[Step]. </summary>
        public void SetAngle(IFloat angleRadians, float? resolvedRadians = null)
        {
            switch (angleRadians)
            {
                case FloatMinMax v:
                    SetAngleRange(v.Min, v.Max, resolvedRadians);
                    break;
                case FloatMinMaxStep v:
                    SetAngleRange(v.Min, v.Max, resolvedRadians);
                    break;
                default:
                    SetAngleRadians(GetRepresentative(angleRadians));
                    break;
            }
        }

        public void SetAngleRadians(float radians)
        {
            _hasRange = false;
            _currentRadians = radians;
            MarkDirtyRepaint();
        }

        public void SetAngleRange(float minRadians, float maxRadians, float? resolvedRadians = null)
        {
            _hasRange = true;
            _minRadians = minRadians;
            _maxRadians = maxRadians;
            _currentRadians = resolvedRadians ?? (minRadians + maxRadians) * 0.5f;
            MarkDirtyRepaint();
        }

        private static float GetRepresentative(IFloat value) => value switch
        {
            FloatValue v => v.Value,
            FloatMinMax v => (v.Min + v.Max) * 0.5f,
            FloatMinMaxStep v => (v.Min + v.Max) * 0.5f,
            _ => 0f,
        };

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            var size = contentRect.size;
            if (size.x <= 0f || size.y <= 0f) return;

            var center = size * 0.5f;
            var radius = Mathf.Min(size.x, size.y) * 0.5f - ArrowHeadLength;
            if (radius <= 0f) return;

            var painter = ctx.painter2D;

            // Circle outline - polyline (no Painter2D.Arc dependency, same approach EasePreviewCanvas uses).
            painter.strokeColor = CircleColor;
            painter.lineWidth = 2f;
            painter.BeginPath();
            for (var i = 0; i <= CircleSegments; i++)
            {
                var t = i / (float)CircleSegments * Mathf.PI * 2f;
                var point = center + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius;
                if (i == 0) painter.MoveTo(point);
                else painter.LineTo(point);
            }

            painter.Stroke();

            if (_hasRange)
            {
                DrawArrow(painter, center, radius, _minRadians, MinArrowColor);
                DrawArrow(painter, center, radius, _maxRadians, MaxArrowColor);
            }

            DrawArrow(painter, center, radius, _currentRadians, CurrentArrowColor);
        }

        // Radians measured counter-clockwise from +X, screen Y grows downward so sin flips.
        private static void DrawArrow(Painter2D painter, Vector2 center, float radius, float angleRadians, Color color)
        {
            var direction = new Vector2(Mathf.Cos(angleRadians), -Mathf.Sin(angleRadians));
            var tip = center + direction * radius;
            var shaftEnd = center + direction * Mathf.Max(radius - ArrowHeadLength, 0f);

            painter.strokeColor = color;
            painter.lineWidth = 3f;
            painter.BeginPath();
            painter.MoveTo(center);
            painter.LineTo(shaftEnd);
            painter.Stroke();

            var normal = new Vector2(-direction.y, direction.x);
            var headBaseA = shaftEnd + normal * (ArrowHeadWidth * 0.5f);
            var headBaseB = shaftEnd - normal * (ArrowHeadWidth * 0.5f);

            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(tip);
            painter.LineTo(headBaseA);
            painter.LineTo(headBaseB);
            painter.ClosePath();
            painter.Fill();
        }
    }
}