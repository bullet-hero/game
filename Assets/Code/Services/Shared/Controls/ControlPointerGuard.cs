using BH.Core.Utils;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Controls
{
    // A pointer press that lands on the UI belongs to the UI, not to the avatar. Nothing in the input
    // stack says so on its own: a driver reads the mouse straight off the Input System, one layer below
    // UI Toolkit, so the click that opens the pause menu also teleports the cursor onto the pause button
    // and walks the avatar there.
    //
    // The question is asked as an ALLOW-LIST - "is the pointer on the one element the game is played
    // through" - and not as a deny-list over what looks interactive. A deny-list has to name what counts
    // (focusable? a Button? something with a Clickable?) and every answer is wrong somewhere: a Button's
    // focusable flag is a UI Toolkit implementation detail, and the editor's timelines take drags without
    // being focusable at all. An allow-list only has to be told where the game is, once per screen, and
    // everything that covers it - a panel, a modal, a menu, a dropdown - blocks by simply being on top.
    //
    // The surface is marked in UXML with the class below (the editor's viewport, the game screen), and a
    // screen that marks nothing falls back to its own document root, which is the same statement for a
    // screen that is nothing but game.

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

        // Written out rather than routed through RuntimePanelUtils.ScreenToPanel, because the two
        // coordinate systems meeting here disagree about Y and that helper does not say which one it
        // wants: an Input-style screen position has its origin at the BOTTOM-left, a panel position at
        // the TOP-left. Feeding it the wrong way round mirrors the whole screen - the bottom timeline
        // panel reads as a phantom panel of the same height along the TOP, the toolbar's buttons only
        // register while the pointer is near the bottom, and a band across the middle behaves correctly
        // because it is its own mirror image. The flip belongs where it can be seen.
        //
        // The panel's own size comes from its root layout rather than from PanelSettings' reference
        // resolution, so every scale mode lands on the same number the elements were laid out with.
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
