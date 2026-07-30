using BH.SDK.Models.Primitives;

namespace BH.Core.Services.Pools
{
    public class InframeEffectIdPool : BaseIdPool<EffectId>
    {
        public InframeEffectIdPool(ResourceSettings resourceSettings) : base(resourceSettings.InframeCapacity)
        {
            
        }

        // EffectId is Guid-backed - new() resolves to the struct default (Guid.Empty ==
        // EffectId.Null), the same value every time, which made every avatar creation past the
        // first effect id throw (NativeHashMap.Add on a duplicate key in EffectInstancesGroup) and
        // silently abort - always mint a genuinely unique id here, same intent as
        // InframeObjectIdPool's counter, just Guid instead of int.
        protected override EffectId CreateNew() => EffectId.NewGuid();
    }
}