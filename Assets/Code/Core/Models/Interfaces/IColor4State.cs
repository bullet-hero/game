using BH.SDK.Models.Enums.Values;
using Unity.Mathematics;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IColor4State)
    public interface IColor4State
    {
        public ColorType GetStateType();
        public float4 GetValue();
        public float4 GetValue2();
        public int GetAdditional();
    }
}