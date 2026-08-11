using System;
using BH.SDK.Models.Primitives;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.Groups
{
    public struct ShapeInstancesFrameGroup : IDisposable
    {
        // access by shapeIndex (objectId => instanceIndex => shapeInstanceIndex)
        
        public NativeArray<ColliderId> ColliderIds;
        public NativeArray<float4> ShapeUVs;
        // Both are runtime Batch*ID values written per entity every frame. MaterialMeshInfo treats
        // a positive Material as a BatchMaterialID and a positive Mesh as a BatchMeshID, which is
        // what lets the mesh vary per object at all - it used to be hardcoded to -1, i.e. index 0
        // of the RenderMeshArray, i.e. the shared quad for every object in the game.
        public NativeArray<int> MaterialIds;
        public NativeArray<int> MeshIds;
        public NativeArray<float4x4> ShapeColorMatrices;
        
        public NativeArray<bool> ShapeVisibles;
        public NativeArray<float4x4> ShapeMatrices;

        public ShapeInstancesFrameGroup(int maxInstances)
        {
            ColliderIds = new NativeArray<ColliderId>(maxInstances, Allocator.Persistent);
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