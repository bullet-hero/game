using BH.SDK.Models.Enums.Values;
using Unity.Mathematics;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IVector3State)
    public interface IVector3State
    {
        public VectorType GetStateType();
        public float3 GetValue();
        public float3 GetValue2();
        public float GetAdditional();
    }
}