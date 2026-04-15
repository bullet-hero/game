using System.Runtime.InteropServices;
using Core.Models.Values;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.Player.Models
{
    [StructLayout(LayoutKind.Sequential)] // for HLSL compatibility
    [VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)] // only for graphics buffer
    public struct UniversalVFXData
    {
        // Core
        public bool Core_Loop; // 1 byte
        public uint Core_ParticleCount; // 4 bytes
        public Vector2 Core_LifetimeBounds; // 8 bytes
        public Vector2 Core_ParticlePivot; // 8 bytes
        public int Core_ParticleTextureIndex; // 4 bytes
        
        // Shape
        public int Shape_Type; // 4 bytes
        public float Shape_CircleRadius; // 4 bytes
        public float Shape_Arc; // 4 bytes
        public float Shape_CircleThickness; // 4 bytes
        public Vector2 Shape_LineStart; // 8 bytes
        public Vector2 Shape_LineEnd; // 8 bytes
        public float Shape_ConeBaseRadius; // 4 bytes
        public float Shape_ConeTopRadius; // 4 bytes
        public float Shape_ConeHeight; // 4 bytes
        public float Shape_TorusRadiusMinor; // 4 bytes
        public float Shape_TorusRadiusMajor; // 4 bytes
        public int ShapeSpread_Type; // 4 bytes
        public float ShapeSpread_Spread; // 4 bytes
        public float ShapeSpread_Speed; // 4 bytes
        
        // Forces
        public Vector3 Forces_OrbitalVelocity; // 12 bytes
        public Vector3 Forces_OrbitalCenterOffset; // 12 bytes
        public Vector2 Forces_StartVelocityMin; // 8 bytes
        public Vector2 Forces_StartVelocityMax; // 8 bytes
        public Vector2 Forces_LinearVelocity; // 8 bytes
        public Vector2 Forces_LinearForce; // 8 bytes
        public float Forces_StartGravityMin; // 4 bytes
        public float Forces_StartGravityMax; // 4 bytes
        public float Forces_StartAngularVelocityMin; // 4 bytes
        public float Forces_StartAngularVelocityMax; // 4 bytes
        public float Forces_VelocitySpeed; // 4 bytes
        
        // Collision
        public Vector2 Collision_Position; // 8 bytes
        public float Collision_Rotation; // 4 bytes
        public Vector2 Collision_Scale; // 8 bytes
        public bool Collision_Has; // 1 byte
        
        // Colors
        public Color Color_A; // 16 bytes
        public Color Color_B; // 16 bytes
        public int Color_Type; // 4 bytes
        public GradientState Color_Gradient; // 384 bytes
        public Vector2 Color_BySpeedRange; // 8 bytes
        
        // Scales
        public Vector2 Scale_A; // 8 bytes
        public Vector2 Scale_B; // 8 bytes
        public int Scale_Type; // 4 bytes
        public CurveState Scale_CurveX; // 192 bytes
        public CurveState Scale_CurveY; // 192 bytes
        public Vector2 Scale_BySpeedRange; // 8 bytes
        
        // Angles
        public float Angle_A; // 4 bytes
        public float Angle_B; // 4 bytes
        public int Angle_Type; // 4 bytes
        public CurveState Angle_Curve; // 192 bytes
        public Vector2 Angle_BySpeedRange; // 8 bytes
    }
}