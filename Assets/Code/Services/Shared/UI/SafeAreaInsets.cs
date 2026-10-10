using System;
using UnityEngine;

namespace BH.Services.Shared.UI
{
    // FRACTIONS OF THE SCREEN, not pixels: independent of the panel's scale mode, no copy of Unity's formula.
    // Y is flipped on purpose (Screen.safeArea is bottom-up). Why the rest: Docs/Architecture/UI_LAYOUT.md

    /// <summary> How far each edge of a panel must move inward to clear the device's cutouts. </summary>
    public readonly struct SafeAreaInsets : IEquatable<SafeAreaInsets>
    {
        public static readonly SafeAreaInsets None = new(0f, 0f, 0f, 0f);

        // A FLOOR, not a term: an edge a cutout already clears is not pushed in twice. Panel points; 12 =
        // --radius-panel.

        /// <summary> The inset every edge gets even where the device reports no cutout, in panel points. </summary>
        public const float MinInset = 12f;

        /// <summary> Cap on <see cref="MinInset"/>, per axis, so two edges can never eat a whole panel. </summary>
        private const float MaxMinInsetFraction = 0.25f;

        public readonly float Left;
        public readonly float Top;
        public readonly float Right;
        public readonly float Bottom;

        public bool IsZero => Left == 0f && Top == 0f && Right == 0f && Bottom == 0f;

        public SafeAreaInsets(float left, float top, float right, float bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        /// <summary>
        /// Converts <see cref="Screen.safeArea"/> into panel-space insets for a root of
        /// <paramref name="panelSize"/>, each edge floored at <paramref name="minInset"/> panel points.
        /// A degenerate screen or panel resolves to <see cref="None"/>.
        /// </summary>
        public static SafeAreaInsets Resolve(Rect safeArea, Vector2 screenSize, Vector2 panelSize,
            float minInset)
        {
            if (screenSize.x <= 0f || screenSize.y <= 0f) return None;
            if (panelSize.x <= 0f || panelSize.y <= 0f) return None;

            var normalized = Normalize(safeArea, screenSize);

            var minX = Mathf.Min(minInset, panelSize.x * MaxMinInsetFraction);
            var minY = Mathf.Min(minInset, panelSize.y * MaxMinInsetFraction);

            return new SafeAreaInsets(
                Mathf.Max(normalized.xMin * panelSize.x, minX),
                Mathf.Max((1f - normalized.yMax) * panelSize.y, minY),
                Mathf.Max((1f - normalized.xMax) * panelSize.x, minX),
                Mathf.Max(normalized.yMin * panelSize.y, minY));
        }

        /// <summary>
        /// <paramref name="safeArea"/> as a fraction of the screen, clamped to it and still bottom-up.
        /// This is the device-independent form other systems (camera framing) can read.
        /// </summary>
        public static Rect Normalize(Rect safeArea, Vector2 screenSize)
        {
            if (screenSize.x <= 0f || screenSize.y <= 0f) return new Rect(0f, 0f, 1f, 1f);

            var xMin = Mathf.Clamp01(safeArea.xMin / screenSize.x);
            var yMin = Mathf.Clamp01(safeArea.yMin / screenSize.y);
            var xMax = Mathf.Clamp01(safeArea.xMax / screenSize.x);
            var yMax = Mathf.Clamp01(safeArea.yMax / screenSize.y);

            return Rect.MinMaxRect(xMin, yMin, Mathf.Max(xMin, xMax), Mathf.Max(yMin, yMax));
        }

        public bool Equals(SafeAreaInsets other) => Left.Equals(other.Left) && Top.Equals(other.Top)
            && Right.Equals(other.Right) && Bottom.Equals(other.Bottom);
        public override bool Equals(object obj) => obj is SafeAreaInsets other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Left, Top, Right, Bottom);

        public override string ToString() => $"({Left}, {Top}, {Right}, {Bottom})";
    }
}
