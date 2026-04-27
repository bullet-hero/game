using System;
using BH.Shared.Collections;
using Core.Models.Ids;
using Core.Models.Values;

namespace Core.Models.Groups
{
    public struct ColliderGroup : IDisposable
    {
        public NativeListedHashMap<ColliderId, ColliderShapeState> CompositeShapes;
        
        public void Dispose()
        {
            CompositeShapes.Dispose();
        }
    }
}