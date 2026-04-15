using System;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace Core.Utils
{
    public static class EffectShaderStatic
    {
        // -----------------------------------------------------------------------------
        // Shader IDs
        // -----------------------------------------------------------------------------

        public static readonly int Loop = Shader.PropertyToID(nameof(Loop));
        public static readonly int ParticleCount = Shader.PropertyToID(nameof(ParticleCount));
        public static readonly int LifetimeBounds = Shader.PropertyToID(nameof(LifetimeBounds));
        public static readonly int Pivot = Shader.PropertyToID(nameof(Pivot));
        public static readonly int GravityConstraint = Shader.PropertyToID(nameof(GravityConstraint));
        public static readonly int ParticleTexture = Shader.PropertyToID(nameof(ParticleTexture));
        
        public static readonly int StartGravityMin = Shader.PropertyToID(nameof(StartGravityMin));
        public static readonly int StartGravityMax = Shader.PropertyToID(nameof(StartGravityMax));
        public static readonly int StartVelocityMin = Shader.PropertyToID(nameof(StartVelocityMin));
        public static readonly int StartVelocityMax = Shader.PropertyToID(nameof(StartVelocityMax));
        public static readonly int StartAngularVelocityMin = Shader.PropertyToID(nameof(StartAngularVelocityMin));
        public static readonly int StartAngularVelocityMax = Shader.PropertyToID(nameof(StartAngularVelocityMax));
        public static readonly int OrbitalVelocity = Shader.PropertyToID(nameof(OrbitalVelocity));
        public static readonly int LinearVelocity = Shader.PropertyToID(nameof(LinearVelocity));
        public static readonly int OrbitalCenterOffset = Shader.PropertyToID(nameof(OrbitalCenterOffset));
        public static readonly int VelocitySpeed = Shader.PropertyToID(nameof(VelocitySpeed));
        public static readonly int LinearForce = Shader.PropertyToID(nameof(LinearForce));
        
        public static readonly int ShapeType = Shader.PropertyToID(nameof(ShapeType));
        public static readonly int CircleRadius = Shader.PropertyToID(nameof(CircleRadius));
        public static readonly int ShapeArc = Shader.PropertyToID(nameof(ShapeArc));
        public static readonly int CircleThickness = Shader.PropertyToID(nameof(CircleThickness));
        public static readonly int LineStart = Shader.PropertyToID(nameof(LineStart));
        public static readonly int LineEnd = Shader.PropertyToID(nameof(LineEnd));
        public static readonly int ConeBaseRadius = Shader.PropertyToID(nameof(ConeBaseRadius));
        public static readonly int ConeTopRadius = Shader.PropertyToID(nameof(ConeTopRadius));
        public static readonly int ConeHeight = Shader.PropertyToID(nameof(ConeHeight));
        public static readonly int TorusRadiusMinor = Shader.PropertyToID(nameof(TorusRadiusMinor));
        public static readonly int TorusRadiusMajor = Shader.PropertyToID(nameof(TorusRadiusMajor));
        public static readonly int ShapeSpreadType = Shader.PropertyToID(nameof(ShapeSpreadType));
        public static readonly int ShapeSpread = Shader.PropertyToID(nameof(ShapeSpread));
        public static readonly int ShapeSpreadSpeed = Shader.PropertyToID(nameof(ShapeSpreadSpeed));
        
        public static readonly int OutputCollisionBuffer = Shader.PropertyToID(nameof(OutputCollisionBuffer));
        public static readonly int CollisionPosition = Shader.PropertyToID(nameof(CollisionPosition));
        public static readonly int CollisionRotation = Shader.PropertyToID(nameof(CollisionRotation));
        public static readonly int CollisionScale = Shader.PropertyToID(nameof(CollisionScale));
        public static readonly int HasCollision = Shader.PropertyToID(nameof(HasCollision));
        
        public static readonly int ColorA = Shader.PropertyToID(nameof(ColorA));
        public static readonly int ColorB = Shader.PropertyToID(nameof(ColorB));
        public static readonly int ColorType = Shader.PropertyToID(nameof(ColorType));
        public static readonly int Gradient = Shader.PropertyToID(nameof(Gradient));
        public static readonly int ColorBySpeedRange = Shader.PropertyToID(nameof(ColorBySpeedRange));
        
        public static readonly int ScaleA = Shader.PropertyToID(nameof(ScaleA));
        public static readonly int ScaleB = Shader.PropertyToID(nameof(ScaleB));
        public static readonly int ScaleType = Shader.PropertyToID(nameof(ScaleType));
        public static readonly int ScaleCurveX = Shader.PropertyToID(nameof(ScaleCurveX));
        public static readonly int ScaleCurveY = Shader.PropertyToID(nameof(ScaleCurveY));
        public static readonly int ScaleBySpeedRange = Shader.PropertyToID(nameof(ScaleBySpeedRange));
        
        public static readonly int AngleA = Shader.PropertyToID(nameof(AngleA));
        public static readonly int AngleB = Shader.PropertyToID(nameof(AngleB));
        public static readonly int AngleType = Shader.PropertyToID(nameof(AngleType));
        public static readonly int AngleCurve = Shader.PropertyToID(nameof(AngleCurve));
        public static readonly int AngleBySpeedRange = Shader.PropertyToID(nameof(AngleBySpeedRange));

        public const int Index_Loop = 0;
        public const int Index_ParticleCount = 1;
        public const int Index_LifetimeBounds = 2;
        public const int Index_Pivot = 3;
        public const int Index_GravityConstraint = 4;
        public const int Index_ParticleTexture = 5;
        
        public const int Index_StartGravityMin = 6;
        public const int Index_StartGravityMax = 7;
        public const int Index_StartVelocityMin = 8;
        public const int Index_StartVelocityMax = 9;
        public const int Index_StartAngularVelocityMin = 10;
        public const int Index_StartAngularVelocityMax = 11;
        public const int Index_OrbitalVelocity = 12;
        public const int Index_LinearVelocity = 13;
        public const int Index_OrbitalCenterOffset = 14;
        public const int Index_VelocitySpeed = 15;
        public const int Index_LinearForce = 16;
        
        public const int Index_ShapeType = 17;
        public const int Index_CircleRadius = 18;
        public const int Index_ShapeArc = 19;
        public const int Index_CircleThickness = 20;
        public const int Index_LineStart = 21;
        public const int Index_LineEnd = 22;
        public const int Index_ConeBaseRadius = 23;
        public const int Index_ConeTopRadius = 24;
        public const int Index_ConeHeight = 25;
        public const int Index_TorusRadiusMinor = 26;
        public const int Index_TorusRadiusMajor = 27;
        public const int Index_ShapeSpreadType = 28;
        public const int Index_ShapeSpread = 29;
        public const int Index_ShapeSpreadSpeed = 30;
        
        public const int Index_OutputCollisionBuffer = 31;
        public const int Index_CollisionPosition = 32;
        public const int Index_CollisionRotation = 33;
        public const int Index_CollisionScale = 34;
        public const int Index_HasCollision = 35;
        
        public const int Index_ColorType = 36;
        public const int Index_ColorA = 37;
        public const int Index_ColorB = 38;
        public const int Index_Gradient = 39;
        public const int Index_ColorBySpeedRange = 40;
        
        public const int Index_ScaleType = 41;
        public const int Index_ScaleA = 42;
        public const int Index_ScaleB = 43;
        public const int Index_ScaleCurveX = 44;
        public const int Index_ScaleCurveY = 45;
        public const int Index_ScaleBySpeedRange = 46;
        
        public const int Index_AngleType = 47;
        public const int Index_AngleA = 48;
        public const int Index_AngleB = 49;
        public const int Index_AngleCurve = 50;
        public const int Index_AngleBySpeedRange = 51;
        
        public const int UserPropertyCount = 52;
        public const int UserPropertyCountToAlloc = 64; // to prevent cache misses
        
        public static readonly UniversalVFXProperty[] UserProperties = new UniversalVFXProperty[UserPropertyCount]
        {
            // Core
            new(Loop, typeof(bool), Index_Loop),
            new(ParticleCount, typeof(uint), Index_ParticleCount),
            new(LifetimeBounds, typeof(Vector2), Index_LifetimeBounds),
            new(Pivot, typeof(Vector2), Index_Pivot),
            new(GravityConstraint, typeof(Vector2), Index_GravityConstraint),
            new(ParticleTexture, typeof(Texture2D), Index_ParticleTexture),
            
            // Forces
            new(StartGravityMin, typeof(float), Index_StartGravityMin),
            new(StartGravityMax, typeof(float), Index_StartGravityMax),
            new(StartVelocityMin, typeof(Vector2), Index_StartVelocityMin),
            new(StartVelocityMax, typeof(Vector2), Index_StartVelocityMax),
            new(StartAngularVelocityMin, typeof(float), Index_StartAngularVelocityMin),
            new(StartAngularVelocityMax, typeof(float), Index_StartAngularVelocityMax),
            new(OrbitalVelocity, typeof(Vector3), Index_OrbitalVelocity),
            new(LinearVelocity, typeof(Vector2), Index_LinearVelocity),
            new(OrbitalCenterOffset, typeof(Vector3), Index_OrbitalCenterOffset),
            new(VelocitySpeed, typeof(Vector2), Index_VelocitySpeed),
            new(LinearForce, typeof(Vector2), Index_LinearForce),
            
            // Shape
            new(ShapeType, typeof(int), Index_ShapeType),
            new(CircleRadius, typeof(float), Index_CircleRadius),
            new(ShapeArc, typeof(float), Index_ShapeArc),
            new(CircleThickness, typeof(float), Index_CircleThickness),
            new(LineStart, typeof(Vector2), Index_LineStart),
            new(LineEnd, typeof(Vector2), Index_LineEnd),
            new(ConeBaseRadius, typeof(float), Index_ConeBaseRadius),
            new(ConeTopRadius, typeof(float), Index_ConeTopRadius),
            new(ConeHeight, typeof(float), Index_ConeHeight),
            new(TorusRadiusMinor, typeof(float), Index_TorusRadiusMinor),
            new(TorusRadiusMajor, typeof(float), Index_TorusRadiusMajor),
            new(ShapeSpreadType, typeof(int), Index_ShapeSpreadType),
            new(ShapeSpread, typeof(float), Index_ShapeSpread),
            new(ShapeSpreadSpeed, typeof(float), Index_ShapeSpreadSpeed),
            
            // Collision
            new(OutputCollisionBuffer, typeof(GraphicsBuffer), Index_OutputCollisionBuffer),
            new(CollisionPosition, typeof(Vector2), Index_CollisionPosition),
            new(CollisionRotation, typeof(float), Index_CollisionRotation),
            new(CollisionScale, typeof(Vector2), Index_CollisionScale),
            new(HasCollision, typeof(bool), Index_HasCollision),
            
            // Colors
            new(ColorType, typeof(int), Index_ColorType),
            new(ColorA, typeof(Color), Index_ColorA),
            new(ColorB, typeof(Color), Index_ColorB),
            new(Gradient, typeof(Gradient), Index_Gradient),
            new(ColorBySpeedRange, typeof(Vector2), Index_ColorBySpeedRange),
            
            // Scales
            new(ScaleType, typeof(int), Index_ScaleType),
            new(ScaleA, typeof(Vector2), Index_ScaleA),
            new(ScaleB, typeof(Vector2), Index_ScaleB),
            new(ScaleCurveX, typeof(AnimationCurve), Index_ScaleCurveX),
            new(ScaleCurveY, typeof(AnimationCurve), Index_ScaleCurveY),
            new(ScaleBySpeedRange, typeof(Vector2), Index_ScaleBySpeedRange),
            
            // Angles
            new(AngleType, typeof(int), Index_AngleType),
            new(AngleA, typeof(float), Index_AngleA),
            new(AngleB, typeof(float), Index_AngleB),
            new(AngleCurve, typeof(AnimationCurve), Index_AngleCurve),
            new(AngleBySpeedRange, typeof(Vector2), Index_AngleBySpeedRange),
        };
    }

    public readonly struct UniversalVFXProperty
    {
        public readonly int ShaderID;
        public readonly Type PropertyType;
        public readonly int Index;

        public bool Managed => PropertyType.IsClass;

        public UniversalVFXProperty(int shaderID, Type propertyType, int index)
        {
            ShaderID = shaderID;
            PropertyType = propertyType;
            Index = index;
        }
    }
}