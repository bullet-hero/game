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
    }
}
