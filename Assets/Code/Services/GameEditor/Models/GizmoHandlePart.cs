namespace BH.Services.GameEditor.Models
{
    /// <summary> Which piece of a gizmo handle set a given inframe render object represents.
    /// Every piece is grabbable - grabbing ShaftX/ShaftY behaves identically to grabbing the
    /// corresponding AxisX/AxisY head/box (GizmosInputService.TryHitTest translates a
    /// ShaftX/ShaftY hit into AxisX/AxisY before returning, so nothing downstream needs to know
    /// shafts exist as a separate case). </summary>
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
