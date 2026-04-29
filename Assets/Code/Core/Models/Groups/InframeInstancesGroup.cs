using System;
using Core.Models.Instances;
using Unity.Collections;

namespace Core.Models.Groups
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