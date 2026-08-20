using System;
using UnityEngine;

namespace BH.Services.Shared.UI
{
    // The conversion is done in FRACTIONS OF THE SCREEN rather than in pixels, and that is what makes
    // it independent of the panel's scale mode. `PanelSettings` here is `ScaleWithScreenSize` against a
    // 1920x1080 reference, so a panel point is not a screen pixel and the ratio moves with the device;
    // reimplementing Unity's own scale formula would mean keeping a copy of it in lockstep forever.
    // A fraction of the screen is a fraction of the panel whatever the scale, so multiplying by the
    // root's own layout size lands in panel points with no scale term anywhere.
    //
    // The Y axis is flipped on purpose: `Screen.safeArea` is bottom-up like the rest of `Screen`, while
    // every UI Toolkit inset is top-down.
    //
    // It sits in `Services.Shared` rather than next to `Services.Root`'s `SafeAreaService`, which owns
    // it, because it is screen-independent math with no dependency of its own, and the camera framing
    // and HUD work that will want the same numbers lives in other `Services.*` assemblies.

    /// <summary> How far each edge of a panel must move inward to clear the device's cutouts. </summary>
    public readonly struct SafeAreaInsets : IEquatable<SafeAreaInsets>
    {
        public static readonly SafeAreaInsets None = new(0f, 0f, 0f, 0f);

        // A FLOOR, not a term: an edge already cleared by a cutout is not pushed in twice, so a phone
        // keeps exactly the inset its notch asks for and every edge that reports nothing - which on a
        // desktop monitor is all four of them - still gets this much. It is what makes one number
        // serve both platforms, and it is why the whole system is worth running on PC at all.
        //
        // It is in PANEL POINTS, like every number in a stylesheet here, so it scales with the panel
        // exactly as the UI it is holding off the edge does. 12 is `--radius-panel`: a docked panel's
        // own corner radius is the smallest gap at which the rounding reads as a corner rather than as
        // a clipped edge, and against this UI's scale (a field is 54 points tall) it is a hairline.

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
