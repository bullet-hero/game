using System;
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
        public bool loop = EffectStatic.Core_LoopDefault;
        public uint particleCount = EffectStatic.Core_ParticleCountDefault;
        public Vector2 lifetimeBounds = EffectStatic.Core_LifetimeBoundsDefault;
        public Vector2 pivot = EffectStatic.Core_PivotDefault;
        // Vector2 GravityConstraint = Core_GravityConstraintDefault;
        public Texture2D particleTexture;

        [Header("Shape")]
        public EffectShapeType shapeType = (EffectShapeType)EffectStatic.Shape_TypeDefault;
        public float circleRadius = EffectStatic.Shape_CircleRadiusDefault;
        public float shapeArc = EffectStatic.Shape_ArcDefault;
        public float circleThickness = EffectStatic.Shape_CircleThicknessDefault;
        public Vector2 lineStart = EffectStatic.Shape_LineStartDefault;
        public Vector2 lineEnd = EffectStatic.Shape_LineEndDefault;
        public float coneBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
        public float coneTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
        public float coneHeight = EffectStatic.Shape_ConeHeightDefault;
        public float torusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
        public float torusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
        public EffectShapeSpreadType shapeSpreadType = (EffectShapeSpreadType)EffectStatic.ShapeSpread_TypeDefault;
        public float shapeSpread = EffectStatic.ShapeSpread_SpreadDefault;
        public float shapeSpreadSpeed = EffectStatic.ShapeSpread_SpeedDefault;

        [Header("Forces")]
        public float startGravityModifierMin = EffectStatic.Forces_StartGravityMinDefault;
        public float startGravityModifierMax = EffectStatic.Forces_StartGravityMaxDefault;
        public Vector2 startVelocityMin = EffectStatic.Forces_StartVelocityMinDefault;
        public Vector2 startVelocityMax = EffectStatic.Forces_StartVelocityMaxDefault;
        public float startAngularVelocityMin = EffectStatic.Forces_StartAngularVelocityMinDefault;
        public float startAngularVelocityMax = EffectStatic.Forces_StartAngularVelocityMaxDefault;
        public Vector3 orbitalVelocity = EffectStatic.Forces_OrbitalVelocityDefault;
        public Vector2 linearVelocity = EffectStatic.Forces_LinearVelocityDefault;
        public Vector3 orbitalCenterOffset = EffectStatic.Forces_OrbitalCenterOffsetDefault;
        public float velocitySpeedModifier = EffectStatic.Forces_VelocitySpeedDefault;
        public Vector2 linearForce = EffectStatic.Forces_LinearForceDefault;
        
        [Header("Collision")]
        // GraphicsBuffer OutputCollisionBuffer
        public Vector2 collisionPosition = EffectStatic.Collision_PositionDefault;
        public float collisionRotation = EffectStatic.Collision_RotationDefault;
        public Vector2 collisionScale = EffectStatic.Collision_ScaleDefault;
        public bool hasCollision = EffectStatic.Collision_HasDefault;
        
        [Header("Colors")]
        public Color colorA = EffectStatic.Color_ADefault;
        public Color colorB = EffectStatic.Color_BDefault;
        public EffectColorType colorType = (EffectColorType)EffectStatic.Color_TypeDefault;
        public Gradient gradient = EffectStatic.GetDefaultGradient();
        public Vector2 colorBySpeedRange = EffectStatic.Color_BySpeedRangeDefault;
        
        [Header("Scales")]
        public Vector2 scaleA = EffectStatic.Scale_ADefault;
        public Vector2 scaleB = EffectStatic.Scale_BDefault;
        public EffectScaleType scaleType = (EffectScaleType)EffectStatic.Scale_TypeDefault;
        public AnimationCurve scaleCurveX = EffectStatic.GetDefaultCurve();
        public AnimationCurve scaleCurveY = EffectStatic.GetDefaultCurve();
        public Vector2 scaleBySpeedRange = EffectStatic.Scale_BySpeedRangeDefault;
        
        [Header("Angles")]
        public float angleA = EffectStatic.Angle_ADefault;
        public float angleB = EffectStatic.Angle_BDefault;
        public EffectAngleType angleType = (EffectAngleType)EffectStatic.Angle_TypeDefault;
        public AnimationCurve angleCurve = EffectStatic.GetDefaultCurve();
        public Vector2 angleBySpeedRange = EffectStatic.Angle_BySpeedRangeDefault;

        private void Start()
        {
            
        }
    }
}