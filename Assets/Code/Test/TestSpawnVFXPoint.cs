using UnityEngine;
using UnityEngine.VFX;

namespace Test
{
    [VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)] // only for graphics buffer
    public struct TestSpawnVFXPoint
    {
        public Vector3 Position;
    }
}