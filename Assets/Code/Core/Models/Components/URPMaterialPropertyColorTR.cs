using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace BH.Core.Models.Components
{
    [MaterialProperty("_ColorTR", -1)]
    public struct URPMaterialPropertyColorTR : IComponentData
    {
        public float4 Value;
    }
}