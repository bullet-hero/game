using BH.Core.Models.States;
using BH.Shared.Collections;

namespace BH.GamePlayer.Models.Effects
{
    public struct EffectControlData
    {
        public float LocalTime;
        public float StopLocalTime;
        public bool HasStopLocalTime;

        public EffectControlData(float localTime, EffectConfigState configState)
        {
            LocalTime = localTime;
            HasStopLocalTime = configState.hasStopLocalTime;
            StopLocalTime = configState.stopLocalTime;
        }
    }
}