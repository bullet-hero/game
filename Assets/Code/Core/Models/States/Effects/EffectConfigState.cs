using System;
using BH.SDK.Models.Objects;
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

        public static EffectConfigState Default = new()
        {
            stopLocalTime = EffectRules.StopLocalFrame_Default,
            hasStopLocalTime = EffectRules.HasStopLocalFrame_Default,
        };
        
        public EffectConfigState(EffectObject effectObject, int framerate)
        {
            hasStopLocalTime = effectObject.HasStopLocalFrame;
            stopLocalTime = FrameUtils.ToTime(effectObject.StopLocalFrame, framerate);
        }
    }
}