using System;
using BH.Shared.Collections;
using Core.Models.Instances;
using Core.Models.Keyframes;
using Core.Services;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct TextureInstancesGroup : IDisposable
    {
        public NativeHashMap<int, TextureInstance> TextureInstances;
        public NativeListedHashMap<int, ClrState> ClrStates;
        public NativeHashMap<int, int> ResourceId2MaterialId;

        public void Dispose()
        {
            TextureInstances.Dispose();
            ClrStates.Dispose();
            ResourceId2MaterialId.Dispose();
        }
    }
}