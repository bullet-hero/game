using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace BH.Core.Models.Components
{
    [MaterialProperty("_GradientColorB", -1)]
    public struct URPMaterialPropertyGradientColorB : IComponentData
    {
        public float4 Value;
    }
}