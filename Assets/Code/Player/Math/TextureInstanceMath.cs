using Unity.Mathematics;

namespace BH.Player.Math
{
    public static class TextureInstanceMath
    {
        public static float4x4 TRS(float3 pos, float rot, float2 sca)
        {
            var sin = math.sin(rot);
            var cos = math.cos(rot);
            
            return new float4x4(
                 cos * sca.x, sin * sca.y, 0f, pos.x,
                -sin * sca.x, cos * sca.y, 0f, pos.y,
                 0f,          0f,          1f, pos.z,
                 0f,          0f,          0f,    1f);
            
            // optimized version of float4x4.TRS
            
            // var r = float3x3.RotateZ(rot);
            // return math.float4x4(
                // math.float4(r.c0 * sca.x, 0.0f),
                // math.float4(r.c1 * sca.y, 0.0f),
                // math.float4(r.c2, 0.0f),
                // math.float4(pos, 1.0f));
        }
    }
}