using BH.GameEditor.Composites.Fields;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    // URP's Shadows/Midtones/Highlights band strip (its curves and colours), draw-only: the limits are the
    // fields under it. Weights follow ShadowsMidtonesHighlightsCurves.shader (hlsl smoothstep, not
    // Mathf.SmoothStep); disabled bands are dimmed.

    /// <summary> The luminance split of a ShadowsMidtonesHighlights keyframe, drawn as URP draws it. </summary>
    public class ShadowsMidtonesHighlightsCanvas : VisualElement
    {
        /// <summary> URP's own three, from its editor shader - an author reading this strip has
        /// almost certainly read that one. </summary>
        private static readonly Color ShadowsColor = new(0.161f, 0.851f, 0.761f);

        /// <inheritdoc cref="ShadowsColor"/>
        private static readonly Color MidtonesColor = new(0.741f, 0.949f, 0.443f);

        /// <inheritdoc cref="ShadowsColor"/>
        private static readonly Color HighlightsColor = new(0.9f, 0.9f, 0.651f);

        private static readonly Color FrameColor = new(1f, 1f, 1f, 0.25f);

        private const int Samples = 96;
        private const float FillAlpha = 0.28f;
        private const float DisabledScale = 0.25f;
        private const float LineWidth = 1.5f;

        private readonly Label _mixed;

        private float _shadowsStart;
        private float _shadowsEnd = 0.3f;
        private float _highlightsStart = 0.55f;
        private float _highlightsEnd = 1f;

        private bool _shadows = true;
        private bool _midtones = true;
        private bool _highlights = true;
        private bool _isMixed;

        public ShadowsMidtonesHighlightsCanvas()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;

            _mixed = new Label(MixedValueUI.Dash)
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    position = Position.Absolute,
                    left = 0, right = 0, top = 0, bottom = 0,
                    unityTextAlign = TextAnchor.MiddleCenter,
                    display = DisplayStyle.None,
                },
            };
            Add(_mixed);
        }

        /// <summary> The two limit pairs, in the order URP states them. </summary>
        public void SetLimits(float shadowsStart, float shadowsEnd, float highlightsStart, float highlightsEnd)
        {
            _shadowsStart = shadowsStart;
            _shadowsEnd = shadowsEnd;
            _highlightsStart = highlightsStart;
            _highlightsEnd = highlightsEnd;
            MarkDirtyRepaint();
        }

        /// <summary> Which bands the keyframe actually applies. A band that is off is drawn faint. </summary>
        public void SetBands(bool shadows, bool midtones, bool highlights)
        {
            _shadows = shadows;
            _midtones = midtones;
            _highlights = highlights;
            MarkDirtyRepaint();
        }

        // NOTHING IS DRAWN WHEN THE SELECTION DISAGREES, and a dash is what the rest of this
        // inspector already shows in that state. Drawing one of the keyframes instead would be a
        // claim about all of them.

        /// <summary> Whether the bound keyframes disagree about any of this. </summary>
        public void SetMixed(bool mixed)
        {
            _isMixed = mixed;
            _mixed.style.display = mixed ? DisplayStyle.Flex : DisplayStyle.None;
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            var width = contentRect.width;
            var height = contentRect.height;

            if (width <= 1f || height <= 1f) return;

            painter.strokeColor = FrameColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(0f, 0f));
            painter.LineTo(new Vector2(width, 0f));
            painter.LineTo(new Vector2(width, height));
            painter.LineTo(new Vector2(0f, height));
            painter.ClosePath();
            painter.Stroke();

            if (_isMixed) return;

            // The x axis runs to the far end of the highlights, or to 1 - whichever is further out,
            // which is what keeps a highlight limit above 1 visible instead of clipped off the edge.
            var scale = Mathf.Max(_highlightsEnd, 1f);

            DrawBand(painter, width, height, scale, Band.Shadows);
            DrawBand(painter, width, height, scale, Band.Midtones);
            DrawBand(painter, width, height, scale, Band.Highlights);
        }

        private enum Band
        {
            Shadows,
            Midtones,
            Highlights,
        }

        private void DrawBand(Painter2D painter, float width, float height, float scale, Band band)
        {
            var color = band switch
            {
                Band.Shadows => ShadowsColor,
                Band.Midtones => MidtonesColor,
                _ => HighlightsColor,
            };

            var enabled = band switch
            {
                Band.Shadows => _shadows,
                Band.Midtones => _midtones,
                _ => _highlights,
            };

            var strength = enabled ? 1f : DisabledScale;

            // Filled first and stroked after, so the line stays legible where two bands overlap.
            painter.fillColor = new Color(color.r, color.g, color.b, FillAlpha * strength);
            painter.BeginPath();
            painter.MoveTo(new Vector2(0f, height));

            for (var i = 0; i < Samples; i++)
                painter.LineTo(Point(i, width, height, scale, band));

            painter.LineTo(new Vector2(width, height));
            painter.ClosePath();
            painter.Fill();

            painter.strokeColor = new Color(color.r, color.g, color.b, strength);
            painter.lineWidth = LineWidth;
            painter.BeginPath();
            painter.MoveTo(Point(0, width, height, scale, band));

            for (var i = 1; i < Samples; i++)
                painter.LineTo(Point(i, width, height, scale, band));

            painter.Stroke();
        }

        // y grows DOWNWARD in a panel, so a weight of 1 is y = 0 and a weight of 0 is y = height.
        private Vector2 Point(int sample, float width, float height, float scale, Band band)
        {
            var t = sample / (float)(Samples - 1);
            var weight = Weight(t * scale, band);

            return new Vector2(t * width, (1f - weight) * height);
        }

        private float Weight(float luminance, Band band)
        {
            var shadows = 1f - SmoothStep(_shadowsStart, _shadowsEnd, luminance);
            var highlights = SmoothStep(_highlightsStart, _highlightsEnd, luminance);

            return band switch
            {
                Band.Shadows => shadows,
                Band.Highlights => highlights,
                _ => Mathf.Max(1f - shadows - highlights, 0f),
            };
        }

        // hlsl's smoothstep, not Mathf's - see the header. Equal edges would divide by zero, and the
        // fields above this graph do not stop an author from typing them, so the step is taken
        // literally there rather than left as a NaN that paints nothing.
        private static float SmoothStep(float edge0, float edge1, float value)
        {
            if (Mathf.Approximately(edge0, edge1)) return value < edge0 ? 0f : 1f;

            var t = Mathf.Clamp01((value - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
