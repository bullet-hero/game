using BH.SDK.Models.Enums.Values;
using Unity.Mathematics;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IColor4State)
    public interface IColor4X4State
    {
        public ColorType GetStateTypeBL();
        public float4 GetValueBL1();
        public float4 GetValueBL2();
        public int GetAdditionalBL();
        
        public ColorType GetStateTypeBR();
        public float4 GetValueBR1();
        public float4 GetValueBR2();
        public int GetAdditionalBR();
        
        public ColorType GetStateTypeTL();
        public float4 GetValueTL1();
        public float4 GetValueTL2();
        public int GetAdditionalTL();
        
        public ColorType GetStateTypeTR();
        public float4 GetValueTR1();
        public float4 GetValueTR2();
        public int GetAdditionalTR();
        
        public float4x4 GetValues1();
        public float4x4 GetValues2();
        public float4 GetAdditional();
    }
}