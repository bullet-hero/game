using System;
using BH.Shared.Collections;
using Core.Models.Values;

namespace Core.Models.Groups
{
    public struct ColliderGroup : IDisposable
    {
        public NativeListedHashMap<int, ColliderShapeState> Colliders;
        
        public void Dispose()
        {
            Colliders.Dispose();
        }
    }
}