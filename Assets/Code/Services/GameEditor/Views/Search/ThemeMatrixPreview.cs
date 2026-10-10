using BH.Core.Models;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views.Search
{
    // Plain child elements recoloured per bind, not a Painter2D canvas or an image. Swatches are created
    // ONCE: the slot pools by type and a virtualised list rebinds continuously.

    /// <summary> A theme matrix drawn as a square grid of colour swatches. </summary>
    public class ThemeMatrixPreview : VisualElement
    {
        private readonly VisualElement[] _swatches;

        public ThemeMatrixPreview(int gridSide)
        {
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.flexWrap = Wrap.Wrap;

            _swatches = new VisualElement[ThemeMatrix.Length];
            var swatchSize = Length.Percent(100f / gridSide);

            for (var i = 0; i < _swatches.Length; i++)
            {
                var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
                swatch.style.width = swatchSize;
                swatch.style.height = swatchSize;

                _swatches[i] = swatch;
                Add(swatch);
            }
        }

        /// <summary> Recolours every swatch from the matrix. </summary>
        public void SetMatrix(in ThemeMatrix matrix)
        {
            for (var i = 0; i < _swatches.Length; i++)
            {
                var value = matrix[i];
                _swatches[i].style.backgroundColor = new Color(value.x, value.y, value.z, value.w);
            }
        }

        // Plain white, matching ThemeMatrix.Default - the fallback FrameMath.GetTheme uses for a
        // Null or unregistered ThemeId. The preview then honestly reflects what picking Null renders
        // as, rather than showing an arbitrary placeholder glyph.

        /// <summary> What a Null theme resolves to at playback time. </summary>
        public void SetNull()
        {
            for (var i = 0; i < _swatches.Length; i++)
                _swatches[i].style.backgroundColor = Color.white;
        }
    }
}
