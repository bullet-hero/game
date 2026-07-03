// ReSharper disable InconsistentNaming

using Unity.Mathematics;

namespace BH.Shared
{
    public struct defaults
    {
        public static readonly float2 position = new(0f, 0f);
        public static readonly float layer = 0f;
        public static readonly int layer_int = 0;
        public static readonly float rotation = 0f;
        public static readonly float2 scale = new(1f, 1f);
        public static readonly float scaleUniform = 1f;
        public static readonly float2 size = new(1f, 1f);
        
        public static readonly float2 anchor_min = alignment.center_middle;
        public static readonly float2 anchor_max = alignment.center_middle;
        public static readonly float2 pivot = alignment.center_middle;
        
        public static readonly float zoom = 1f;
        public static readonly float4 color = Shared.color.white;
        public static readonly (float4, float4) color2 = (color, color);
        public static readonly float4x4 color4x4 = new(color, color, color, color);
        public static readonly float2 shake = new(0f, 0f);
        
        // (x, y) - tilling, (z, w) - offset
        public static readonly float4 uv = new(1f, 1f, 0f, 0f);
    }
}