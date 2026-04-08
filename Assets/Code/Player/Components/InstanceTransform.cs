using Core.Math;
using Unity.Entities;
using Unity.Mathematics;

namespace BH.Player.Components
{
    public struct InstanceTransform : IComponentData
    {
        public float2 Pos;
        public float  Rot;
        public float2 Sca;
        
        public float LayerZ;

        public static readonly InstanceTransform Default = new()
        {
            Pos = new float2(0f, 0f),
            Rot = 0f,
            Sca = new float2(1f, 1f),
            LayerZ = 0f,
        };
        
        public float4x4 TRS()
        {
            var sin = math.sin(Rot);
            var cos = math.cos(Rot);
            
            return new float4x4(
                cos * Sca.x,  sin * Sca.y, 0f,  Pos.x,
                -sin * Sca.x, cos * Sca.y, 0f,  Pos.y,
                0f,           0f,          1f, LayerZ,
                0f,           0f,          0f,     1f);
            
            // optimized version of float4x4.TRS
            
            // var r = float3x3.RotateZ(rot);
            // return math.float4x4(
            // math.float4(r.c0 * sca.x, 0.0f),
            // math.float4(r.c1 * sca.y, 0.0f),
            // math.float4(r.c2, 0.0f),
            // math.float4(pos, 1.0f));
        }

        public void Multiply(InstanceTransform parentTransform)
        {
            // 1. Sca
            Sca = parentTransform.Sca * Sca;
            
            // 2. Rot
            Rot = parentTransform.Rot + Rot;
            
            // 3. Pos
            var rotatedPos = Pos.RotateVector(parentTransform.Rot);
            var scaledPos = rotatedPos * parentTransform.Sca;
            Pos = parentTransform.Pos + scaledPos;
        }
    }
}