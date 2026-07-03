using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace BH.Core.Models.Components
{
    [MaterialProperty("_ColorTL", -1)]
    public struct URPMaterialPropertyColorTL : IComponentData
    {
        public float4 Value;
    }
}