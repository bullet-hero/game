using UnityEngine;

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
        
        public static readonly int StartGravityModifierMin = Shader.PropertyToID(nameof(StartGravityModifierMin));
        public static readonly int StartGravityModifierMax = Shader.PropertyToID(nameof(StartGravityModifierMax));
        public static readonly int StartVelocityMin = Shader.PropertyToID(nameof(StartVelocityMin));
        public static readonly int StartVelocityMax = Shader.PropertyToID(nameof(StartVelocityMax));
        public static readonly int StartAngularVelocityMin = Shader.PropertyToID(nameof(StartAngularVelocityMin));
        public static readonly int StartAngularVelocityMax = Shader.PropertyToID(nameof(StartAngularVelocityMax));
        public static readonly int OrbitalVelocity = Shader.PropertyToID(nameof(OrbitalVelocity));
        public static readonly int LinearVelocity = Shader.PropertyToID(nameof(LinearVelocity));
        public static readonly int OrbitalCenterOffset = Shader.PropertyToID(nameof(OrbitalCenterOffset));
        public static readonly int VelocitySpeedModifier = Shader.PropertyToID(nameof(VelocitySpeedModifier));
        public static readonly int LinearForce = Shader.PropertyToID(nameof(LinearForce));
        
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
    }
}