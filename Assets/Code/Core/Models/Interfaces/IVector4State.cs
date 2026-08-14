using BH.SDK.Models.Enums.Values;
using Unity.Mathematics;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IVector4State)
    public interface IVector4State
    {
        public VectorType GetStateType();
        public float4 GetValue();
        public float4 GetValue2();
        public float GetAdditional();
    }
}