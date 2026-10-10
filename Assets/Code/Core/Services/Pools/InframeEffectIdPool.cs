using BH.SDK.Models.Primitives;

namespace BH.Core.Services.Pools
{
    public class InframeEffectIdPool : BaseIdPool<EffectId>
    {
        public InframeEffectIdPool(ResourceSettings resourceSettings) : base(resourceSettings.InframeCapacity)
        {
            
        }

        // Must mint a unique Guid: new() is Guid.Empty == EffectId.Null, and the duplicate key threw in
        // EffectInstancesGroup.
        protected override EffectId CreateNew() => EffectId.NewGuid();
    }
}