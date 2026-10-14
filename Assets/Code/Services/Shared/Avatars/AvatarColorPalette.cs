using System;
using System.Collections.Generic;
using System.Globalization;
using BH.SDK.Models.Values;

namespace BH.Services.Shared.Avatars
{
    // Recipe: OKLCH, hues every 30 degrees from 29 (red), lightness 0.45 / 0.60 / 0.75 / 0.88, the largest
    // in-gamut chroma capped at 0.18; then 8 sRGB greys. Curate by editing lines - nothing else reads the order.

    /// <summary> The colours the Avatar screen offers: 12 hues at 4 lightness rungs, then 8 greys. </summary>
    public static class AvatarColorPalette
    {
        /// <summary> Swatches per hue, deep to pale - one row of the swatch grid. </summary>
        public const int Rungs = 4;

        private static readonly string[] Hex =
        {
            "#A20906", "#D6493B", "#FF8575", "#FFC8C0",
            "#7F4400", "#BC6700", "#FE8D00", "#FFCCA4",
            "#6A5200", "#9E7B00", "#D5A700", "#FFD253",
            "#4F5D00", "#788B00", "#A3BC00", "#CBE749",
            "#006729", "#009A42", "#45CC6A", "#75F893",
            "#006456", "#009581", "#00CAB0", "#00F9D9",
            "#00616C", "#0091A1", "#00C4DA", "#72ECFF",
            "#005C87", "#0089C7", "#41B9FF", "#B0DEFF",
            "#2F46B7", "#5575EA", "#8DAAFF", "#C8D7FF",
            "#6631A9", "#9161DB", "#BB97FF", "#DDCEFF",
            "#871E85", "#B850B4", "#EA7FE5", "#FFBFFA",
            "#9B0553", "#CF467E", "#FF7CAC", "#FFC5D6",
            "#FFFFFF", "#DBDBDB", "#B6B6B6", "#929292",
            "#6D6D6D", "#494949", "#242424", "#000000",
        };

        private static List<Color4Value> _colors;

        /// <summary> Every swatch, opaque, in offer order. Shared - copy one before storing it. </summary>
        public static IReadOnlyList<Color4Value> Colors => _colors ??= Parse();

        private static List<Color4Value> Parse()
        {
            var colors = new List<Color4Value>(Hex.Length);
            foreach (var hex in Hex)
            {
                var rgb = int.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                colors.Add(new Color4Value(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f,
                    (rgb & 0xFF) / 255f, 1f));
            }

            return colors;
        }
    }
}
