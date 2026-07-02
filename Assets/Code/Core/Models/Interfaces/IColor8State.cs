using BH.SDK.Models.Enum.Values;
using Unity.Mathematics;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IColor4State)
    public interface IColor8State
    {
        public ColorType GetTypeA();
        public float4 GetValueA1();
        public float4 GetValueA2();
        public int GetAdditionalA();
        
        public ColorType GetTypeB();
        public float4 GetValueB1();
        public float4 GetValueB2();
        public int GetAdditionalB();
    }
}