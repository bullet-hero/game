// ReSharper disable InconsistentNaming

using BH.SDK.Rules;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Shared
{
    // Fallback values for when an object has ZERO keyframes for a given field (an empty
    // Positions/Sizes/Rotations/etc. list is valid, sanctioned data - not a bug or missing data).
    // FrameMath.GetGlobalXxx(..., ref slice, ..., defaults.xxx) already returns this fallback
    // whenever slice.Length == 0, so any OTHER code reading a per-object keyframe slice (e.g.
    // TryGetSlice + slice[0]) must apply the same fallback explicitly instead of assuming at
    // least one keyframe exists - see BuildInstancesJob for the canonical read pattern.
    public struct defaults
    {
        public static readonly float2 position = new(0f, 0f);
        public static readonly float layer = 0f;
        public static readonly int layer_int = 0;
        public static readonly float rotation = 0f;
        public static readonly float2 scale = new(1f, 1f);
        public static readonly float scaleUniform = 1f;
        public static readonly float2 size = new(1f, 1f);
        
        public static readonly float cameraZoom = ValueRules.DefaultZoom;
        public static readonly float2 anchor_min = alignment.center_middle;
        public static readonly float2 anchor_max = alignment.center_middle;
        public static readonly float2 pivot = alignment.center_middle;
        
        public static readonly float4 color = Shared.color.white;
        public static readonly (float4, float4) color2 = (color, color);
        public static readonly float4x4 color4x4 = new(color, color, color, color);
        public static readonly float2 shake = new(0f, 0f);
        
        // (x, y) - tilling, (z, w) - offset
        public static readonly float4 uv = new(1f, 1f, 0f, 0f);
    }
}