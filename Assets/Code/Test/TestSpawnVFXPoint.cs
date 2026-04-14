using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.VFX;

namespace Test
{
    [StructLayout(LayoutKind.Sequential)] // for HLSL compatibility
    [VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)] // only for graphics buffer
    public struct TestSpawnVFXPoint
    {
        public Vector3 Position;
    }
}