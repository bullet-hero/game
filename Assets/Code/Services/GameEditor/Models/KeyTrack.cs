namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// One lane/track shown by LocalTimelineView for a bound RectObject-derived object OR a bound
    /// LevelTrack (audio) - which owner a given KeyTrack value means is disambiguated by KeyId
    /// (ObjectId vs AudioId), not by this enum itself.
    /// Position..Pivot apply to every object type; Color/UV/FontSize are reused across
    /// ShapeObject (Color = per-corner color, UV) and TextObject (Color = plain color,
    /// FontSize) since a given ObjectId is only ever one concrete type at a time. Volume/StereoPan
    /// are the LevelTrack (audio) tracks - LevelTrackEffects.Volumes/StereoPans.
    ///
    /// CameraPosition..PlayerCollision below are EventsTimelineView's level-global tracks (no
    /// owning ObjectId/AudioId at all, unlike everything above - one List&lt;TKeyframe&gt; for the
    /// whole level) - see LevelKeyOperationTypes (Services.GameEditor.Utils), the counterpart to
    /// KeyOperationTypes/AudioKeyOperationTypes for this third group of values.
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
        Fillment,
        Appearing,
        Volume,
        StereoPan,

        // CameraEvents
        CameraPosition,
        CameraRotation,
        CameraZoom,
        CameraPivot,
        CameraShake,

        // GameEvents
        Marker,
        Checkpoint,
        ScreenLimit,
        Background,
        Theme,

        // PostProcessingEvents
        Bloom,
        Chromatic,
        Vignette,
        Lens,
        Grain,
        MotionBlur,
        ColorCurves,
        LiftGammaGain,
        ShadowsMidtonesHighlights,
        WhiteBalance,
        AnalogGlitch,
        DigitalGlitch,

        // PlayerEvents
        PlayerVisible,
        PlayerControl,
        PlayerCollision,
        PlayerSize,
        PlayerSpeed,
    }
}
