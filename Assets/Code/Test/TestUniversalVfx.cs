using BHSDK.Models;
using BHSDK.Models.Enum.Effects;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.VFX;

namespace Test
{
    public class TestUniversalVfx : MonoBehaviour
    {
        public VisualEffect effect;

        [Header("Core")]
        public bool loop = EffectStatic.LoopDefault;
        public uint particleCount = EffectStatic.ParticleCountDefault;
        public Vector2 lifetimeBounds = EffectStatic.LifetimeBoundsDefault;
        public Vector2 pivot = EffectStatic.PivotDefault;
        // Vector2 GravityConstraint = GravityConstraintDefault;
        public Texture2D particleTexture;

        [Header("Shape")]
        public EffectShapeType shapeType = EffectStatic.ShapeTypeDefault;
        public float circleRadius = EffectStatic.CircleRadiusDefault;
        public float shapeArc = EffectStatic.ShapeArcDefault;
        public float circleThickness = EffectStatic.CircleThicknessDefault;
        public Vector2 lineStart = EffectStatic.LineStartDefault;
        public Vector2 lineEnd = EffectStatic.LineEndDefault;
        public float coneBaseRadius = EffectStatic.ConeBaseRadiusDefault;
        public float coneTopRadius = EffectStatic.ConeTopRadiusDefault;
        public float coneHeight = EffectStatic.ConeHeightDefault;
        public float torusRadiusMinor = EffectStatic.TorusRadiusMinorDefault;
        public float torusRadiusMajor = EffectStatic.TorusRadiusMajorDefault;
        public EffectShapeSpreadType shapeSpreadType = EffectStatic.ShapeSpreadTypeDefault;
        public float shapeSpread = EffectStatic.ShapeSpreadDefault;
        public float shapeSpreadSpeed = EffectStatic.ShapeSpreadSpeedDefault;

        [Header("Forces")]
        public float startGravityModifierMin = EffectStatic.StartGravityMinDefault;
        public float startGravityModifierMax = EffectStatic.StartGravityMaxDefault;
        public Vector2 startVelocityMin = EffectStatic.StartVelocityMinDefault;
        public Vector2 startVelocityMax = EffectStatic.StartVelocityMaxDefault;
        public float startAngularVelocityMin = EffectStatic.StartAngularVelocityMinDefault;
        public float startAngularVelocityMax = EffectStatic.StartAngularVelocityMaxDefault;
        public Vector3 orbitalVelocity = EffectStatic.OrbitalVelocityDefault;
        public Vector2 linearVelocity = EffectStatic.LinearVelocityDefault;
        public Vector3 orbitalCenterOffset = EffectStatic.OrbitalCenterOffsetDefault;
        public float velocitySpeedModifier = EffectStatic.VelocitySpeedDefault;
        public Vector2 linearForce = EffectStatic.LinearForceDefault;
        
        [Header("Collision")]
        // GraphicsBuffer OutputCollisionBuffer
        public Vector2 collisionPosition = EffectStatic.CollisionPositionDefault;
        public float collisionRotation = EffectStatic.CollisionRotationDefault;
        public Vector2 collisionScale = EffectStatic.CollisionScaleDefault;
        public bool hasCollision = EffectStatic.HasCollisionDefault;
        
        [Header("Colors")]
        public Color colorA = EffectStatic.ColorADefault;
        public Color colorB = EffectStatic.ColorBDefault;
        public EffectColorType colorType = EffectStatic.ColorTypeDefault;
        public Gradient gradient = EffectStatic.GetDefaultGradient();
        public Vector2 colorBySpeedRange = EffectStatic.ColorBySpeedRangeDefault;
        
        [Header("Scales")]
        public Vector2 scaleA = EffectStatic.ScaleADefault;
        public Vector2 scaleB = EffectStatic.ScaleBDefault;
        public EffectScaleType scaleType = EffectStatic.ScaleTypeDefault;
        public AnimationCurve scaleCurveX = EffectStatic.GetDefaultCurve();
        public AnimationCurve scaleCurveY = EffectStatic.GetDefaultCurve();
        public Vector2 scaleBySpeedRange = EffectStatic.ScaleBySpeedRangeDefault;
        
        [Header("Angles")]
        public float angleA = EffectStatic.AngleADefault;
        public float angleB = EffectStatic.AngleBDefault;
        public EffectAngleType angleType = EffectStatic.AngleTypeDefault;
        public AnimationCurve angleCurve = EffectStatic.GetDefaultCurve();
        public Vector2 angleBySpeedRange = EffectStatic.AngleBySpeedRangeDefault;
    }
}