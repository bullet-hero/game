using System.Runtime.InteropServices;
using UnityEngine.VFX;

namespace BH.Player.Models.Effects
{
    [StructLayout(LayoutKind.Sequential)] // for HLSL compatibility
    [VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)] // only for graphics buffer
    public struct EffectCollisionData
    {
        // Yes, this is not an atomic and int value is not accurate and representative, race condition is guaranteed.
        // In practice this is used as a bool value (any collision in any effect at the time)
        public int CollisionCount;
    }
}