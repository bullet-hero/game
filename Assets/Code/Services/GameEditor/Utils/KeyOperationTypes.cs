using System;
using BH.GameEditor.Operations.Keyframes;
using BH.GameEditor.Operations.KeyframeValues;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Maps a KeyTrack to its structural OpKeyXxx (Add/Remove/Move) operation Type, for
    /// OperationPool.Get(Type) - shared by every caller that needs to add/remove/move a keyframe
    /// without knowing the exact closed generic type (InspectorKeyView, LocalTimelineView, the
    /// global Delete-key handler). KeyTrack.Color is the one ambiguous track (Texture vs Text
    /// objects share it but use different Keyframe/KeyState shapes), resolved from the object.
    /// </summary>
    public static class KeyOperationTypes
    {
        public static Type GetStructural(KeyTrack track, RectObject obj) => track switch
        {
            KeyTrack.Position => typeof(OpKeyPosition),
            KeyTrack.Rotation => typeof(OpKeyRotation),
            KeyTrack.Scale => typeof(OpKeyScale),
            KeyTrack.Size => typeof(OpKeySize),
            KeyTrack.AnchorMin => typeof(OpKeyAnchorMin),
            KeyTrack.AnchorMax => typeof(OpKeyAnchorMax),
            KeyTrack.Pivot => typeof(OpKeyPivot),
            KeyTrack.UV => typeof(OpKeyShapeUV),
            KeyTrack.FontSize => typeof(OpKeyTextFontSize),
            KeyTrack.Fillment => typeof(OpKeyTextFillment),
            KeyTrack.Appearing => typeof(OpKeyTextAppearing),
            KeyTrack.Color => obj is ShapeObject ? typeof(OpKeyShapeColor) : typeof(OpKeyTextColor),
            _ => throw new ArgumentOutOfRangeException(nameof(track), track, null),
        };

        /// <summary> Same idea as GetStructural, but for the in-place OpKeyXxxValue counterpart -
        /// added for GizmosInputService, which needs this dynamically by track since one service
        /// drags several of these (unlike InspectorKeyXxxView, which each hardcode their own single
        /// OpKeyXxxValue type), and since widened to every track a paste can carry. Mirrors
        /// GetStructural one-for-one now, KeyTrack.Color included. </summary>
        public static Type GetValue(KeyTrack track, RectObject obj) => track switch
        {
            KeyTrack.Position => typeof(OpKeyPositionValue),
            KeyTrack.Rotation => typeof(OpKeyRotationValue),
            KeyTrack.Scale => typeof(OpKeyScaleValue),
            KeyTrack.Size => typeof(OpKeySizeValue),
            KeyTrack.AnchorMin => typeof(OpKeyAnchorMinValue),
            KeyTrack.AnchorMax => typeof(OpKeyAnchorMaxValue),
            KeyTrack.Pivot => typeof(OpKeyPivotValue),
            KeyTrack.UV => typeof(OpKeyShapeUVValue),
            KeyTrack.FontSize => typeof(OpKeyTextFontSizeValue),
            KeyTrack.Fillment => typeof(OpKeyTextFillmentValue),
            KeyTrack.Appearing => typeof(OpKeyTextAppearingValue),
            KeyTrack.Color => obj is ShapeObject ? typeof(OpKeyShapeColorValue) : typeof(OpKeyTextColorValue),
            _ => throw new ArgumentOutOfRangeException(nameof(track), track, null),
        };
    }
}
