using Unity.Collections;

// ReSharper disable InconsistentNaming

namespace BH.Shared
{
    public struct constants
    {
        public const int jobInnerBatchCount = CollectionHelper.CacheLineSize;
    }
}