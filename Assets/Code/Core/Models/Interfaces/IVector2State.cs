using BH.SDK.Models.Enums.Values;
using Unity.Mathematics;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IVector2State)
    public interface IVector2State
    {
        public VectorType GetStateType();
        public float2 GetValue();
        public float2 GetValue2();
        public float GetAdditional();
    }
}