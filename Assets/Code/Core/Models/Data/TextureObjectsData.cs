using System;
using BH.Shared.Collections;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Unity.Collections;

namespace Core.Models.Data
{
    public struct TextureObjectsData : IDisposable
    {
        public NativeHashMap<int, TextureObjectInstance> TextureObjects;
        public NativeListedHashMap<int, ClrInstance> ClrInstance;

        public void Dispose()
        {
            TextureObjects.Dispose();
            ClrInstance.Dispose();
        }
    }
}