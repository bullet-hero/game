using System;
using BH.Shared.Collections;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct TextureObjectsGroup : IDisposable
    {
        public NativeHashMap<int, TextureInstanceState> TextureInstances;
        public NativeListedHashMap<int, ClrState> ClrStates;

        public void Dispose()
        {
            TextureInstances.Dispose();
            ClrStates.Dispose();
        }
    }
}