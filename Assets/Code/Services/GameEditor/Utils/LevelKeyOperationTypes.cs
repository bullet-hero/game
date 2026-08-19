using System;
using BH.GameEditor.Operations.LevelKeyframes;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Level-global counterpart of KeyOperationTypes/AudioKeyOperationTypes - maps a KeyTrack to
    /// its structural OpXxx (Add/Remove/Move) Type for OperationPool.Get(Type), for the subset of
    /// KeyTrack values that have no owning ObjectId/AudioId at all (EventsTimelineView's tracks -
    /// CameraEvents/PostProcessingEvents/PlayerEvents/most of GameEvents). Every returned Type
    /// implements ILevelKeyframeOperation, not IKeyframeOperation/IAudioKeyframeOperation.
    /// </summary>
    public static class LevelKeyOperationTypes
    {
        public static Type GetStructural(KeyTrack track) => track switch
        {
            KeyTrack.CameraPosition => typeof(OpCameraKeyPosition),
            KeyTrack.CameraRotation => typeof(OpCameraKeyRotation),
            KeyTrack.CameraZoom => typeof(OpCameraKeyZoom),
            KeyTrack.CameraPivot => typeof(OpCameraKeyPivot),
            KeyTrack.CameraShake => typeof(OpCameraKeyShake),

            KeyTrack.Marker => typeof(OpGameKeyMarker),
            KeyTrack.Checkpoint => typeof(OpGameKeyCheckpoint),
            KeyTrack.ScreenLimit => typeof(OpGameKeyScreenLimit),
            KeyTrack.Background => typeof(OpGameKeyBackground),
            KeyTrack.Theme => typeof(OpGameKeyTheme),

            KeyTrack.Bloom => typeof(OpPostKeyBloom),
            KeyTrack.Chromatic => typeof(OpPostKeyChromatic),
            KeyTrack.Vignette => typeof(OpPostKeyVignette),
            KeyTrack.Lens => typeof(OpPostKeyLens),
            KeyTrack.Grain => typeof(OpPostKeyGrain),
            KeyTrack.MotionBlur => typeof(OpPostKeyMotionBlur),
            KeyTrack.ColorCurves => typeof(OpPostKeyColorCurves),
            KeyTrack.LiftGammaGain => typeof(OpPostKeyLiftGammaGain),
            KeyTrack.ShadowsMidtonesHighlights => typeof(OpPostKeyShadowsMidtonesHighlights),
            KeyTrack.WhiteBalance => typeof(OpPostKeyWhiteBalance),
            KeyTrack.AnalogGlitch => typeof(OpPostKeyAnalogGlitch),
            KeyTrack.DigitalGlitch => typeof(OpPostKeyDigitalGlitch),

            KeyTrack.PlayerVisible => typeof(OpPlayerKeyVisible),
            KeyTrack.PlayerControl => typeof(OpPlayerKeyControl),
            KeyTrack.PlayerCollision => typeof(OpPlayerKeyCollision),
            KeyTrack.PlayerSize => typeof(OpPlayerKeySize),
            KeyTrack.PlayerSpeed => typeof(OpPlayerKeySpeed),

            _ => throw new ArgumentOutOfRangeException(nameof(track), track, null),
        };
    }
}
