using Core.Models.Values;

namespace BH.Player.Models
{
    public struct EffectFrameData
    {
        public float LocalTime;
        public float StopTime;
        public bool HasStopTime;
        public bool ParticleCollider;

        public EffectFrameData(float localTime, ref EffectCoreState state)
        {
            LocalTime = localTime;
            StopTime = state.StopTime;
            HasStopTime = state.ParticleCollider;
            ParticleCollider = state.ParticleCollider;
        }
    }
}