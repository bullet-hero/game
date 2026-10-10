using BH.Core.Utils;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Controls
{
    // A press on the UI belongs to the UI. An ALLOW-LIST: "is the pointer on the element the game is played
    // through", marked in UXML by the class below (no mark = the document root).
    // Docs/Issues/CONTROLS_HISTORY.md

    /// <summary>
    /// Whether a screen-space pointer is over the UI rather than over the game.
    /// </summary>
    public static class ControlPointerGuard
    {
        /// <summary>USS class marking the element the game is played through.</summary>
        public const string SurfaceClass = "control-surface";

        /// <summary> The element steering is allowed on: the marked one, or the whole screen. </summary>
        public static VisualElement FindSurface(VisualElement root)
            => root?.Q(className: SurfaceClass) ?? root;

        public static bool IsOverUi(VisualElement surface, float2 screenPixels)
        {
            var panel = surface?.panel;
            if (panel == null) return false;

            if (!TryScreenToPanel(panel, screenPixels, out var point)) return false;

            var picked = panel.Pick(point);

            // Nothing at all under the pointer is not the UI - it is a gap in the tree, and a gap is game.
            if (picked == null) return false;

            return !ReferenceEquals(picked, surface);
        }

        // By hand, not RuntimePanelUtils.ScreenToPanel: screen Y is bottom-up, panel Y top-down, and a wrong
        // flip mirrors the whole screen. The panel size comes from the root layout, not the reference
        // resolution.
        private static bool TryScreenToPanel(IPanel panel, float2 screenPixels, out Vector2 point)
        {
            point = default;

            var screen = CameraMath.GetScreenRealSize();
            var layout = panel.visualTree.layout;

            if (screen.x <= math.EPSILON || screen.y <= math.EPSILON) return false;
            if (layout.width <= math.EPSILON || layout.height <= math.EPSILON) return false;

            point = new Vector2(
                screenPixels.x / screen.x * layout.width,
                (1f - screenPixels.y / screen.y) * layout.height);

            return true;
        }
    }
}
