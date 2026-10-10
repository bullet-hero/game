namespace BH.Services.GameEditor.Models
{
    /// <summary> One lane shown by LocalTimelineView for a bound object or audio LevelTrack (KeyId says
    /// which). CameraPosition and below are the level-global tracks (see LevelKeyOperationTypes). </summary>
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
