using BH.SDK.Models.Enums.Values;
using Unity.Mathematics;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IColor3State)
    // alpha is not stored: any IColor3State is implicitly fully opaque (alpha = 1)
    public interface IColor3State
    {
        public ColorType GetStateType();
        public float3 GetValue();
        public float3 GetValue2();
        public int GetAdditional();
    }
}
