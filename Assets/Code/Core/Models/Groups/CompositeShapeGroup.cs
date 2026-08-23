using System;
using System.Collections.Generic;
using BH.Core.Models.States;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    // Holds every shape a level can reference as GEOMETRY, game-defined and level-defined alike -
    // see LevelStateBuilder.AddCompositeShapes. Collision reads it by ShapeObject.ColliderId;
    // rendering does not, because a mesh is an engine object built at load rather than level data,
    // so it belongs in ShapeMeshRegistry (see Core's CLAUDE.md, "Registries vs. Groups" - the line
    // is whose data it is, not whether it is managed).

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
