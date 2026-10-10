namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// Which piece of a gizmo handle set an inframe render object represents. A shaft hit is translated
    /// to its axis head/box by GizmosInputService.TryHitTest, so nothing downstream sees it.
    /// </summary>
    public enum GizmoHandlePart : byte
    {
        ShaftX,
        ShaftY,
        AxisX,
        AxisY,
        Center,
        Ring,
    }

    /// <summary> Only meaningful in GizmosMode.Anchors, where a single object's handle set is
    /// actually two independent points (AnchorMin/AnchorMax) drawn with the same Position-style
    /// shape. None everywhere else. </summary>
    public enum AnchorPoint : byte
    {
        None,
        Min,
        Max,
    }
}
