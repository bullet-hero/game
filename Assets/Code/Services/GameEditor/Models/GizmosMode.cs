namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// Which viewport gizmo is active for the selection. None shows only the plain selection border
    /// (InframeSelectionService); the handle services are no-ops for every mode below it.
    /// </summary>
    public enum GizmosMode : byte
    {
        None = 0,
        Position = 1,
        Rotation = 2,
        Scale = 3,
        Size = 4,
        Anchors = 5,
        Pivot = 6,

        // One rung below None: None draws the selection border and no handles, this draws neither.
        // A choice that stays made, unlike holding the preview key; the object stays selected and draggable.

        /// <summary>Selection with nothing drawn over it - no handles and no border.</summary>
        Hidden = 7,
    }

    /// <summary> What one gizmo mode draws, asked in one place so a mode added to the enum cannot
    /// be missed by one of the three services that branch on it. </summary>
    public static class GizmosModeExtensions
    {
        // Written as a set of the two that draw NOTHING rather than as a set of the five that do:
        // a new handle mode is the ordinary case and must work without touching this file, while a
        // new blank mode is the rare one and is exactly the case worth being forced to think about.

        /// <summary> Whether this mode puts draggable handles in the viewport at all. </summary>
        public static bool HasHandles(this GizmosMode mode)
            => mode is not (GizmosMode.None or GizmosMode.Hidden);

        /// <summary> Whether the selection border is drawn around what is selected. </summary>
        public static bool HasSelectionBorder(this GizmosMode mode) => mode != GizmosMode.Hidden;
    }
}
