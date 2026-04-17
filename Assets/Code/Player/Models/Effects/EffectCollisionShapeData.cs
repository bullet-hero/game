using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.Player.Models.Effects
{
    [StructLayout(LayoutKind.Sequential)] // for HLSL compatibility
    [VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)] // only for graphics buffer
    public struct EffectCollisionShapeData
    {
        public Vector2 ShapePosition;
        public Vector2 ShapeScale;
        public float ShapeRotation;
        public int HasCollision;
    }
}