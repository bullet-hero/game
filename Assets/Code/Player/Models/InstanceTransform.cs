using Core.Math;
using Core.Models.Keyframes;
using Unity.Entities;
using Unity.Mathematics;

namespace BH.Player.Models
{
    public struct InstanceTransform : IComponentData
    {
        public float2 Pos;
        public float  Rot;
        public float2 Sca;
        
        public float LayerZ;
        public float2 Anchor;

        public static readonly InstanceTransform Default = new()
        {
            Pos = PosInstance.Default,
            Rot = RotInstance.Default,
            Sca = ScaInstance.Default,
            LayerZ = 0f,
            Anchor = float2.zero,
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

        public void Apply2(InstanceTransform parentTransform)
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
        public void Apply(InstanceTransform parentTransform)
        {
            // 1. Sca
            Sca = parentTransform.Sca * Sca;
            
            // 2. Rot
            Rot = parentTransform.Rot + Rot;
            
            // 3. Pos
            var rotatedOffset = Anchor.RotateVector(parentTransform.Rot);
            var scaledOffset = rotatedOffset * parentTransform.Sca;
            
            var rotatedPos = Pos.RotateVector(parentTransform.Rot);
            var scaledPos = rotatedPos * parentTransform.Sca;
            
            Pos = parentTransform.Pos + scaledPos + scaledOffset;
        }
    }
}