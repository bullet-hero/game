using System;
using System.Collections.Generic;
using BH.Core.Models.States;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    // Every shape a level can reference as GEOMETRY. Collision reads it by ShapeObject.ColliderId; a mesh is
    // an engine object and belongs in ShapeMeshRegistry (RUNTIME_MODEL.md, "Registries vs. Groups": whose
    // data it is).

    /// <summary> Triangle soup per shape id, shared by every object colliding with that shape. </summary>
    public struct CompositeShapeGroup : IDisposable
    {
        public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;

        public void Add(ShapeId shapeId, IEnumerable<TriangleShapeState> triangles, int triangleCount)
        {
            CompositeShapes.AddRange(shapeId, triangles, triangleCount);
        }
        public void Remove(ShapeId shapeId)
        {
            CompositeShapes.Remove(shapeId);
        }
        public void Clear()
        {
            CompositeShapes.Clear();
        }

        public CompositeShapeGroup(int compositeShapeCapacity, int shapesCapacity)
        {
            CompositeShapes = new NativeListedHashMap<ShapeId,
                TriangleShapeState>(compositeShapeCapacity, shapesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            CompositeShapes.Dispose();
        }
    }
}
