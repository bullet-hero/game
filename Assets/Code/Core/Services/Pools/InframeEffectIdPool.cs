using BH.SDK.Models.Primitives;

namespace BH.Core.Services.Pools
{
    public class InframeEffectIdPool : BaseIdPool<EffectId>
    {
        public InframeEffectIdPool(ResourceSettings resourceSettings) : base(resourceSettings.InframeCapacity)
        {
            
        }

        protected override EffectId CreateNew() => new();
    }
}