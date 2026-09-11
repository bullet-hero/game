using System;
using BH.SDK.Models.Data;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Utils;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectConfigState
    {
        [FormerlySerializedAs("StopLocalTime")]
        public float stopLocalTime;
        [FormerlySerializedAs("HasStopLocalTime")]
        public bool hasStopLocalTime;

        // NOT EffectRules.StopLocalFrame_Default, which is what stood here: that constant is a
        // FRAME, and this field is SECONDS, so it read as ten seconds where it meant ten frames -
        // the three-kinds confusion (frame / count / delta) in its purest form. It was inert only
        // because the flag beside it is false and EffectTimeData reads the time solely when the
        // flag is set. The honest unset value is zero, and the pair is what says "no stop time".

        /// <summary> The state an effect with no authored config carries - no stop time set. </summary>
        public static readonly EffectConfigState Default = new()
        {
            stopLocalTime = FrameRules.MinTime,
            hasStopLocalTime = EffectRules.HasStopLocalFrame_Default,
        };
        
        public EffectConfigState(EffectData effectData, int framerate)
        {
            hasStopLocalTime = effectData.HasStopLocalFrame;
            stopLocalTime = FrameUtils.ToTime(effectData.StopLocalFrame, framerate);
        }
    }
}