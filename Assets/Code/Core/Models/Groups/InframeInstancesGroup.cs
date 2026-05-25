using System;
using BH.Core.Models.Instances;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct InframeInstancesGroup : IDisposable
    {
        public NativeHashMap<int, TextureInstance> TextureInstances;
        
        public void Dispose()
        {
            TextureInstances.Dispose();
        }
    }
}