using BH.Core.Models.States;

namespace BH.GamePlayer.Models.Effects
{
    public struct EffectFrameData
    {
        public float LocalTime;
        public float StopLocalTime;
        public bool HasStopLocalTime;

        public EffectFrameData(float localTime, ref EffectCoreState state)
        {
            LocalTime = localTime;
            HasStopLocalTime = state.HasStopLocalTime;
            StopLocalTime = state.StopLocalTime;
        }
    }
}