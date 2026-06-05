using System;
using BH.Core.Models.Ids;
using BH.Core.Models.States;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct ColliderGroup : IDisposable
    {
        public NativeListedHashMap<ColliderId, TriangleColliderState> CompositeShapes;

        public ColliderGroup(int compositeShapeCount, int shapesCapacity)
        {
            CompositeShapes = new NativeListedHashMap<ColliderId,
                TriangleColliderState>(compositeShapeCount, shapesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            CompositeShapes.Dispose();
        }
    }
}