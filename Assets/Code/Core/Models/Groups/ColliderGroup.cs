using System;
using BH.Shared.Collections;
using Core.Models.Ids;
using Core.Models.Values;

namespace Core.Models.Groups
{
    public struct ColliderGroup : IDisposable
    {
        public NativeListedHashMap<ColliderId, TriangleColliderState> CompositeShapes;
        
        public void Dispose()
        {
            CompositeShapes.Dispose();
        }
    }
}