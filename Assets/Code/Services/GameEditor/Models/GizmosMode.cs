namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// Which viewport gizmo is currently active for the selected object(s). None = the "gizmos-selection"
    /// toolbar button - only the plain selection border (InframeSelectionService) is shown, no
    /// draggable handles (GizmosOverlayService/GizmosInputService are no-ops for every mode below).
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

        // ONE RUNG BELOW None, and the pair is the whole of it: None draws the selection border and
        // no handles, this draws neither. It exists for the moment an author wants to LOOK at the
        // level - a border around a bullet hides the bullet, and an overlay cannot be judged through
        // its own marching ants. Distinct from holding the preview key, which takes every editor
        // overlay away at once and comes back the moment the key is released: this one is a choice
        // that stays made, and the object is still selected, still inspectable, still draggable in
        // the timelines.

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
