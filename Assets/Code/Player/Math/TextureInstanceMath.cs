using Core.Math;
using Unity.Mathematics;

namespace BH.Player.Math
{
    public static class TextureInstanceMath
    {
        public static float4x4 TRS(float2 pos, float rot, float2 sca, float layerZ)
        {
            var sin = math.sin(rot);
            var cos = math.cos(rot);
            
            return new float4x4(
                 cos * sca.x, sin * sca.y, 0f,  pos.x,
                -sin * sca.x, cos * sca.y, 0f,  pos.y,
                 0f,          0f,          1f, layerZ,
                 0f,          0f,          0f,     1f);
            
            // optimized version of float4x4.TRS
            
            // var r = float3x3.RotateZ(rot);
            // return math.float4x4(
                // math.float4(r.c0 * sca.x, 0.0f),
                // math.float4(r.c1 * sca.y, 0.0f),
                // math.float4(r.c2, 0.0f),
                // math.float4(pos, 1.0f));
        }

        public static void TRS2D(ref float2 pos, ref float rot, ref float2 sca,
            float2 parentPos, float parentRot, float2 parentSca)
        {
            // 1. Sca
            sca = parentSca * sca;
            
            // 2. Rot
            rot = parentRot + rot;
            
            // 3. Pos
            var rotatedPos = pos.RotateVector(parentRot);
            var scaledPos = rotatedPos * parentSca;
            pos = parentPos + scaledPos;
        }
    }
}