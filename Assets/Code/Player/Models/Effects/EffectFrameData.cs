using Core.Models.Values;
using Core.Models.Values.Effects;

namespace BH.Player.Models.Effects
{
    public struct EffectFrameData
    {
        public float LocalTime;
        public float StopLocalTime;
        public bool HasStopLocalTime;
        public bool Collider;

        public EffectFrameData(float localTime, ref EffectCoreState state)
        {
            LocalTime = localTime;
            HasStopLocalTime = state.HasStopLocalTime;
            StopLocalTime = state.StopLocalTime;
            Collider = state.ParticleCollider;
        }
    }
}