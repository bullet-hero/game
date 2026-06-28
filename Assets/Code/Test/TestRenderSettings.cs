using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Test
{
    public struct TestRenderSettings : IComponentData
    {
        public int EntityCount;
        public Entity Prototype;
        
        public float2 SpeedRotate;
        public float2 BorderX;
        public float2 BorderY;
    }
}