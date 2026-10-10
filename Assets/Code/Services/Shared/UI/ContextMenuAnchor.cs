using Unity.Mathematics;

namespace BH.Services.Shared.UI
{
    // A SNAPSHOT taken once when the menu opens, never recomputed: the level plays and the view drifts under
    // an open menu. SurfacePosition is in the surface's own space (world, or timeline content coordinates);
    // only the surface converts it, the menu never interprets it.

    /// <summary> Where a context menu was opened - as a panel position to draw at, and as the
    /// surface's own coordinates to act on. </summary>
    public readonly struct ContextMenuAnchor
    {
        // Kept in UI Toolkit's world (panel) space rather than local to whatever element was pressed:
        // the menu lives in a different subtree from every surface that opens it, so exactly one
        // conversion into ITS local space is correct, and it belongs to the menu.

        /// <summary>Panel-space position of the press - where the menu is drawn.</summary>
        public readonly float2 PanelPosition;

        /// <summary>The same press in the opening surface's own coordinate system.</summary>
        public readonly float2 SurfacePosition;

        public ContextMenuAnchor(float2 panelPosition, float2 surfacePosition)
        {
            PanelPosition = panelPosition;
            SurfacePosition = surfacePosition;
        }
    }
}
