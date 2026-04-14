using BHSDK.Models.Enum.Values;
using Unity.Mathematics;

namespace Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IColor4State)
    public interface IColor4State
    {
        public ColorType GetType();
        public float4 GetValue();
        public float4 GetValue2();
        public float GetAdditional();
    }
}