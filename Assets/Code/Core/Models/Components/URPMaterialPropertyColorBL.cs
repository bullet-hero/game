using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace BH.Core.Models.Components
{
    [MaterialProperty("_ColorBL", -1)]
    public struct URPMaterialPropertyColorBL : IComponentData
    {
        public float4 Value;
    }
}