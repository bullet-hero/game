using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    // Where a context menu was opened, in both of the spaces that answer matters in. It is a SNAPSHOT
    // taken once, when the menu opens, and nothing recomputes it afterwards - that is the whole point
    // of the type.
    //
    // A menu stays open while the editor keeps running underneath it: the level plays, so the camera
    // moves; a timeline scrolls; a panel resizes. Resolving "here" when the item is finally clicked
    // would therefore create the object somewhere the author never pointed at, and the further the
    // view drifted while the menu was up, the further off it lands. Both numbers are captured at the
    // press that opened the menu instead.
    //
    // SurfacePosition is in whatever space the surface itself authors in, because only the surface can
    // convert it: the viewport holds a camera and hands over world coordinates, a timeline holds its
    // own scrollers and hands over content coordinates that TimelineItemsDrawer.TryContentToFrameLane
    // turns into a (frame, lane). The menu itself never interprets it.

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
