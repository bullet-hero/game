using System.Runtime.InteropServices;
using UnityEngine.VFX;

namespace BH.Player.Models
{
    [StructLayout(LayoutKind.Sequential)] // for HLSL compatibility
    [VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)] // only for graphics buffer
    public struct UniversalVFXData
    {
        
    }
}