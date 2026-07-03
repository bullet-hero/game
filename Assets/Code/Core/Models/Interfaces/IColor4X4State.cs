using BH.SDK.Models.Enum.Values;
using Unity.Mathematics;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IColor4State)
    public interface IColor4X4State
    {
        public ColorType GetTypeBL();
        public float4 GetValueBL1();
        public float4 GetValueBL2();
        public int GetAdditionalBL();
        
        public ColorType GetTypeBR();
        public float4 GetValueBR1();
        public float4 GetValueBR2();
        public int GetAdditionalBR();
        
        public ColorType GetTypeTL();
        public float4 GetValueTL1();
        public float4 GetValueTL2();
        public int GetAdditionalTL();
        
        public ColorType GetTypeTR();
        public float4 GetValueTR1();
        public float4 GetValueTR2();
        public int GetAdditionalTR();
    }
}