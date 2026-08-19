using System;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Value-edit counterpart of LevelKeyOperationTypes - maps a KeyTrack to its in-place Op*Value
    /// Type for OperationPool.Get(Type), for the same 27 level-global tracks. Every returned Type
    /// implements ILevelKeyframeValueOperation, not ILevelKeyframeOperation.
    /// </summary>
    public static class LevelKeyValueOperationTypes
    {
        public static Type GetValue(KeyTrack track) => track switch
        {
            KeyTrack.CameraPosition => typeof(OpCameraKeyPositionValue),
            KeyTrack.CameraRotation => typeof(OpCameraKeyRotationValue),
            KeyTrack.CameraZoom => typeof(OpCameraKeyZoomValue),
            KeyTrack.CameraPivot => typeof(OpCameraKeyPivotValue),
            KeyTrack.CameraShake => typeof(OpCameraKeyShakeValue),

            KeyTrack.Marker => typeof(OpGameKeyMarkerValue),
            KeyTrack.Checkpoint => typeof(OpGameKeyCheckpointValue),
            KeyTrack.ScreenLimit => typeof(OpGameKeyScreenLimitValue),
            KeyTrack.Background => typeof(OpGameKeyBackgroundValue),
            KeyTrack.Theme => typeof(OpGameKeyThemeValue),

            KeyTrack.Bloom => typeof(OpPostKeyBloomValue),
            KeyTrack.Chromatic => typeof(OpPostKeyChromaticValue),
            KeyTrack.Vignette => typeof(OpPostKeyVignetteValue),
            KeyTrack.Lens => typeof(OpPostKeyLensValue),
            KeyTrack.Grain => typeof(OpPostKeyGrainValue),
            KeyTrack.MotionBlur => typeof(OpPostKeyMotionBlurValue),
            KeyTrack.ColorCurves => typeof(OpPostKeyColorCurvesValue),
            KeyTrack.LiftGammaGain => typeof(OpPostKeyLiftGammaGainValue),
            KeyTrack.ShadowsMidtonesHighlights => typeof(OpPostKeyShadowsMidtonesHighlightsValue),
            KeyTrack.WhiteBalance => typeof(OpPostKeyWhiteBalanceValue),
            KeyTrack.AnalogGlitch => typeof(OpPostKeyAnalogGlitchValue),
            KeyTrack.DigitalGlitch => typeof(OpPostKeyDigitalGlitchValue),

            KeyTrack.PlayerVisible => typeof(OpPlayerKeyVisibleValue),
            KeyTrack.PlayerControl => typeof(OpPlayerKeyControlValue),
            KeyTrack.PlayerCollision => typeof(OpPlayerKeyCollisionValue),
            KeyTrack.PlayerSize => typeof(OpPlayerKeySizeValue),
            KeyTrack.PlayerSpeed => typeof(OpPlayerKeySpeedValue),

            _ => throw new ArgumentOutOfRangeException(nameof(track), track, null),
        };
    }
}
