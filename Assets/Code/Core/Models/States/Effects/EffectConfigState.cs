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

        // Zero, NOT EffectRules.StopLocalFrame_Default: that is a FRAME and this field is SECONDS (frame /
        // count / delta confusion). The honest unset value is zero, and the flag beside it says "no stop
        // time".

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