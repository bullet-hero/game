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

        public static readonly EffectConfigState Default = new()
        {
            stopLocalTime = EffectRules.StopLocalFrame_Default,
            hasStopLocalTime = EffectRules.HasStopLocalFrame_Default,
        };
        
        public EffectConfigState(EffectData effectData, int framerate)
        {
            hasStopLocalTime = effectData.HasStopLocalFrame;
            stopLocalTime = FrameUtils.ToTime(effectData.StopLocalFrame, framerate);
        }
    }
}