using System;
using BH.Shared.Collections;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Core.Services;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct TextureObjectsGroup : IDisposable
    {
        public NativeHashMap<int, TextureInstanceState> TextureInstances;
        public NativeListedHashMap<int, ClrState> ClrStates;
        
        // TODO add support for user-defined textures
        public NativeList<int> TextureIndex2MaterialId;

        public void Dispose()
        {
            TextureInstances.Dispose();
            ClrStates.Dispose();
            TextureIndex2MaterialId.Dispose();
        }
    }
}