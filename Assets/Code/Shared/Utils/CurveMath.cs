using System.Runtime.CompilerServices;
using BH.SDK.Models.Values;

namespace BH.Shared.Utils
{
    /// <summary>
    /// Cubic Hermite spline sampling between two CurveKeyframeValue keys - the only curve
    /// evaluation code in the project so far (first consumer: CurveEditCanvas, for drawing the
    /// preview line). WeightedMode/TangentMode are ignored (every key is treated as plain
    /// Free-tangent) since no UI edits those yet - see ValueRules.MaxCurveKeys.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class CurveMath
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Evaluate(CurveKeyframeValue a, CurveKeyframeValue b, float time)
        {
            var dt = b.Time - a.Time;
            var t = dt > 0f ? (time - a.Time) / dt : 0f;
            var t2 = t * t;
            var t3 = t2 * t;

            // Standard Hermite basis functions - tangents are dValue/dTime, so they're scaled by
            // the segment's own time span (dt) to convert into the normalized [0,1] t domain.
            var h00 = 2f * t3 - 3f * t2 + 1f;
            var h10 = t3 - 2f * t2 + t;
            var h01 = -2f * t3 + 3f * t2;
            var h11 = t3 - t2;

            return h00 * a.Value + h10 * dt * a.OutTangent + h01 * b.Value + h11 * dt * b.InTangent;
        }
    }
}
