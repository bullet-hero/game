namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// One lane/track shown by LocalTimelineView for a bound RectObject-derived object.
    /// Position..Pivot apply to every object type; Color/UV/FontSize are reused across
    /// TextureObject (Color = per-corner color, UV) and TextObject (Color = plain color,
    /// FontSize) since a given ObjectId is only ever one concrete type at a time.
    /// </summary>
    public enum KeyTrack : byte
    {
        Position,
        Rotation,
        Scale,
        Size,
        AnchorMin,
        AnchorMax,
        Pivot,
        Color,
        UV,
        FontSize,
    }
}
