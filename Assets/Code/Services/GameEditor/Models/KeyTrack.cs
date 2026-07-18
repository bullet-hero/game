namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// One lane/track shown by LocalTimelineView for a bound RectObject-derived object OR a bound
    /// LevelTrack (audio) - which owner a given KeyTrack value means is disambiguated by KeyId
    /// (ObjectId vs AudioId), not by this enum itself.
    /// Position..Pivot apply to every object type; Color/UV/FontSize are reused across
    /// TextureObject (Color = per-corner color, UV) and TextObject (Color = plain color,
    /// FontSize) since a given ObjectId is only ever one concrete type at a time. Volume/StereoPan
    /// are the LevelTrack (audio) tracks - LevelTrackEffects.Volumes/StereoPans.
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
        Volume,
        StereoPan,
    }
}
