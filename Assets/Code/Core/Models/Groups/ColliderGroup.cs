using System;
using BH.Core.Models.Ids;
using BH.Core.Models.Values;
using BH.Shared.Collections;

namespace BH.Core.Models.Groups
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