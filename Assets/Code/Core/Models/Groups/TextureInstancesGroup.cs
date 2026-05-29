using System;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct TextureInstancesGroup : IDisposable
    {
        public NativeHashMap<int, TextureInstance> TextureInstances;
        public NativeListedHashMap<int, ColorKeyState> ClrStates;
        public NativeHashMap<int, int> ResourceId2MaterialId;

        public void Dispose()
        {
            TextureInstances.Dispose();
            ClrStates.Dispose();
            ResourceId2MaterialId.Dispose();
        }
    }
}