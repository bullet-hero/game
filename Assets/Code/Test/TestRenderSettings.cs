using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Test
{
    public struct TestRenderSettings : IComponentData
    {
        public int EntityCount;
        public Entity Prototype;
        public float ZCoefficient;
        
        public float SpeedRotate;
        public Vector2 BorderX;
        public Vector2 BorderY;
    }
}