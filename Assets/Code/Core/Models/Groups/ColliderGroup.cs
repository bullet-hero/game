using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Models.States;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct ColliderGroup : IDisposable
    {
        public NativeListedHashMap<ColliderId, TriangleColliderState> CompositeShapes;

        public void Add(ColliderId colliderId, IEnumerable<TriangleColliderState> triangles, int triangleCount)
        {
            CompositeShapes.AddRange(colliderId, triangles, triangleCount);
        }
        public void Remove(ColliderId colliderId)
        {
            CompositeShapes.Remove(colliderId);
        }
        public void Clear()
        {
            CompositeShapes.Clear();
        }
        
        public ColliderGroup(int compositeShapeCapacity, int shapesCapacity)
        {
            CompositeShapes = new NativeListedHashMap<ColliderId,
                TriangleColliderState>(compositeShapeCapacity, shapesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            CompositeShapes.Dispose();
        }
    }
}