using BH.Core.Models.States;

namespace BH.GamePlayer.Models.Effects
{
    public struct EffectFrameData
    {
        public float LocalTime;
        public float StopLocalTime;
        public bool HasStopLocalTime;

        public EffectFrameData(float localTime, EffectConfigState configState)
        {
            LocalTime = localTime;
            HasStopLocalTime = configState.hasStopLocalTime;
            StopLocalTime = configState.stopLocalTime;
        }
    }
}