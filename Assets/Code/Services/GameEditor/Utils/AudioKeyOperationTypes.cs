using System;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Operations.Keyframes;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Audio (LevelTrack) counterpart of KeyOperationTypes - maps a KeyTrack to its structural
    /// OpKeyXxx (Add/Remove/Move) Type for OperationPool.Get(Type). No object-type branching
    /// needed (unlike KeyOperationTypes.Color) - LevelTrack has only one shape.
    /// </summary>
    public static class AudioKeyOperationTypes
    {
        public static Type GetStructural(KeyTrack track) => track switch
        {
            KeyTrack.Volume => typeof(OpKeyVolume),
            KeyTrack.StereoPan => typeof(OpKeyStereoPan),
            _ => throw new ArgumentOutOfRangeException(nameof(track), track, null),
        };

        /// <summary> In-place value counterpart, mirroring KeyOperationTypes.GetValue - a paste adds
        /// the keyframe with GetStructural and then writes the copied payload with this. </summary>
        public static Type GetValue(KeyTrack track) => track switch
        {
            KeyTrack.Volume => typeof(OpKeyVolumeValue),
            KeyTrack.StereoPan => typeof(OpKeyStereoPanValue),
            _ => throw new ArgumentOutOfRangeException(nameof(track), track, null),
        };
    }
}
