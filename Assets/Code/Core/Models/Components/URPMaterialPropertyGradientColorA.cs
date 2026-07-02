using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace BH.Core.Models.Components
{
    [MaterialProperty("_GradientColorA", -1)]
    public struct URPMaterialPropertyGradientColorA : IComponentData
    {
        public float4 Value;
    }
}