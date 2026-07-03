using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace BH.Core.Models.Components
{
    [MaterialProperty("_ColorBR", -1)]
    public struct URPMaterialPropertyColorBR : IComponentData
    {
        public float4 Value;
    }
}