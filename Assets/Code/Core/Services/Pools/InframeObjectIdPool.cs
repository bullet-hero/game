using BH.SDK.Models.Primitives;

namespace BH.Core.Services.Pools
{
    public class InframeObjectIdPool : BaseIdPool<ObjectId>
    {
        private int _inframeIdCounter;
        
        public InframeObjectIdPool(ResourceSettings resourceSettings) : base(resourceSettings.InframeCapacity)
        {
            _inframeIdCounter = ObjectId.MaxInframeValue;
        }

        protected override ObjectId CreateNew() => new(_inframeIdCounter--);
    }
}