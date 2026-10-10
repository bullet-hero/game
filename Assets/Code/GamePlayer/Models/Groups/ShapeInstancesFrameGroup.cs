using System;
using BH.SDK.Models.Primitives;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.Groups
{
    public struct ShapeInstancesFrameGroup : IDisposable
    {
        // access by shapeIndex (objectId => instanceIndex => shapeInstanceIndex)
        
        public NativeArray<ShapeId> ColliderIds;
        public NativeArray<float4> ShapeUVs;
        // Runtime Batch*ID values written per entity every frame: MaterialMeshInfo reads a positive value as
        // a batch ID, which is what lets the mesh vary per object.
        public NativeArray<int> MaterialIds;
        public NativeArray<int> MeshIds;
        public NativeArray<float4x4> ShapeColorMatrices;
        
        public NativeArray<bool> ShapeVisibles;
        public NativeArray<float4x4> ShapeMatrices;

        public ShapeInstancesFrameGroup(int maxInstances)
        {
            ColliderIds = new NativeArray<ShapeId>(maxInstances, Allocator.Persistent);
            MaterialIds = new NativeArray<int>(maxInstances, Allocator.Persistent);
            MeshIds = new NativeArray<int>(maxInstances, Allocator.Persistent);
            ShapeUVs = new NativeArray<float4>(maxInstances, Allocator.Persistent);
            ShapeColorMatrices = new NativeArray<float4x4>(maxInstances, Allocator.Persistent);

            ShapeVisibles = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            ShapeMatrices = new NativeArray<float4x4>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            ColliderIds.Dispose();
            MaterialIds.Dispose();
            MeshIds.Dispose();
            ShapeUVs.Dispose();
            ShapeColorMatrices.Dispose();

            ShapeVisibles.Dispose();
            ShapeMatrices.Dispose();
        }
    }
}