using BH.Services.GameEditor.Models;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // The one place that decides how each ResolvedValueKind sits inside the shared float4x4. Three
    // consumers need to agree about it - the catalog packs the defaults, the view packs what it
    // read out of the frame, the formatter unpacks it to spell it - and a packing rule restated in
    // three files is the defect this exists to prevent.
    //
    // Columns are used from c0 up, so a kind reading only c0 leaves the rest at zero and every
    // comparison of two packed values stays a plain float4x4 equality.

    /// <summary> Packs and unpacks a row's value into the shared float4x4 carrier. </summary>
    public static class ResolvedValuePack
    {
        public static float4x4 Scalar(float value) => new(new float4(value, 0f, 0f, 0f),
            float4.zero, float4.zero, float4.zero);

        public static float4x4 Float2(in float2 value) => new(new float4(value.x, value.y, 0f, 0f),
            float4.zero, float4.zero, float4.zero);

        public static float4x4 Float4(in float4 value) => new(value, float4.zero, float4.zero, float4.zero);

        public static float4x4 Bool(bool value) => Scalar(value ? 1f : 0f);

        /// <summary> Both band edges plus the auto-size flag - TextFrameData always carries all three. </summary>
        public static float4x4 FontSize(float min, float max, bool autoSize)
            => new(new float4(min, max, autoSize ? 1f : 0f, 0f), float4.zero, float4.zero, float4.zero);

        public static float4x4 Color4X4(in float4x4 value) => value;

        public static float Scalar(in float4x4 packed) => packed.c0.x;
        public static float2 Float2(in float4x4 packed) => packed.c0.xy;
        public static float4 Float4(in float4x4 packed) => packed.c0;
        public static bool Bool(in float4x4 packed) => packed.c0.x != 0f;

        public static float FontSizeMin(in float4x4 packed) => packed.c0.x;
        public static float FontSizeMax(in float4x4 packed) => packed.c0.y;
        public static bool FontSizeAuto(in float4x4 packed) => packed.c0.z != 0f;

        /// <summary> How many components of the carrier a kind actually uses - what the mixed mask spans. </summary>
        public static int ComponentCount(ResolvedValueKind kind) => kind switch
        {
            ResolvedValueKind.Float2 => 2,
            ResolvedValueKind.UV => 4,
            ResolvedValueKind.Color4 => 4,
            ResolvedValueKind.Color4X4 => 4,
            ResolvedValueKind.FontSize => 2,
            _ => 1,
        };
    }
}
