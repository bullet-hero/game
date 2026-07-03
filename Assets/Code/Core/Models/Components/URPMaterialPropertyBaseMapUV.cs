using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace BH.Core.Models.Components
{
    [MaterialProperty("_BaseMap_ST", -1)]
    public struct URPMaterialPropertyBaseMapUV : IComponentData
    {
        public float4 Value;
    }
}