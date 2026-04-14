using Unity.Mathematics;
using UnityEngine;
using UnityEngine.VFX;

namespace Test
{
    public class TestUniversalVfx : MonoBehaviour
    {
        public VisualEffect effect;

        [Header("Core")]
        public bool loop = LoopDefault;
        public uint particleCount = ParticleCountDefault;
        public Vector2 lifetimeBounds = LifetimeBoundsDefault;
        public Vector2 pivot = PivotDefault;
        // Vector2 GravityConstraint = GravityConstraintDefault;
        public Texture2D particleTexture;

        [Header("Shape")]
        public int shapeType = ShapeTypeDefault;
        public float circleRadius = CircleRadiusDefault;
        public float shapeArc = ShapeArcDefault;
        public float circleThickness = CircleThicknessDefault;
        public Vector2 lineStart = LineStartDefault;
        public Vector2 lineEnd = LineEndDefault;
        public float coneBaseRadius = ConeBaseRadiusDefault;
        public float coneTopRadius = ConeTopRadiusDefault;
        public float coneHeight = ConeHeightDefault;
        public float torusRadiusMinor = TorusRadiusMinorDefault;
        public float torusRadiusMajor = TorusRadiusMajorDefault;
        public int shapeSpreadType = ShapeSpreadTypeDefault;
        public float shapeSpread = ShapeSpreadDefault;
        public float shapeSpreadSpeed = ShapeSpreadSpeedDefault;

        [Header("Forces")]
        public float startGravityModifierMin = StartGravityModifierMinDefault;
        public float startGravityModifierMax = StartGravityModifierMaxDefault;
        public Vector2 startVelocityMin = StartVelocityMinDefault;
        public Vector2 startVelocityMax = StartVelocityMaxDefault;
        public float startAngularVelocityMin = StartAngularVelocityMinDefault;
        public float startAngularVelocityMax = StartAngularVelocityMaxDefault;
        public Vector3 orbitalVelocity = OrbitalVelocityDefault;
        public Vector2 linearVelocity = LinearVelocityDefault;
        public Vector3 orbitalCenterOffset = OrbitalCenterOffsetDefault;
        public float velocitySpeedModifier = VelocitySpeedModifierDefault;
        public Vector2 linearForce = LinearForceDefault;
        
        [Header("Collision")]
        // GraphicsBuffer OutputCollisionBuffer
        public Vector2 collisionPosition = CollisionPositionDefault;
        public float collisionRotation = CollisionRotationDefault;
        public Vector2 collisionScale = CollisionScaleDefault;
        public bool hasCollision = HasCollisionDefault;
        
        [Header("Colors")]
        public Color colorA = ColorADefault;
        public Color colorB = ColorBDefault;
        public int colorType = ColorTypeDefault;
        public Gradient gradient = GradientDefault;
        public Vector2 colorBySpeedRange = ColorBySpeedRangeDefault;
        
        [Header("Scales")]
        public Vector2 scaleA = ScaleADefault;
        public Vector2 scaleB = ScaleBDefault;
        public int scaleType = ScaleTypeDefault;
        public AnimationCurve scaleCurveX = ScaleCurveXDefault;
        public AnimationCurve scaleCurveY = ScaleCurveYDefault;
        public Vector2 scaleBySpeedRange = ScaleBySpeedRangeDefault;
        
        [Header("Angles")]
        public float angleA = AngleADefault;
        public float angleB = AngleBDefault;
        public int angleType = AngleTypeDefault;
        public AnimationCurve angleCurve = AngleCurveDefault;
        public Vector2 angleBySpeedRange = AngleBySpeedRangeDefault;

        // -----------------------------------------------------------------------------
        // Defaults
        // -----------------------------------------------------------------------------
        
        public static readonly bool LoopDefault = true;
        public static readonly uint ParticleCountDefault = 10;
        public static readonly Vector2 LifetimeBoundsDefault = new(3f, 3f);
        public static readonly Vector2 PivotDefault = new(0f, 0f);
        public static readonly Vector2 GravityConstraintDefault = new(0f, -9.81f);
        // public static readonly Texture2D ParticleTextureDefault;
        
        public static readonly int ShapeTypeDefault = 0;
        public static readonly float CircleRadiusDefault = 1f;
        public static readonly float ShapeArcDefault = math.PI2;
        public static readonly float CircleThicknessDefault = 1f;
        public static readonly Vector2 LineStartDefault = new(0f, 0f);
        public static readonly Vector2 LineEndDefault = new(1f, 0f);
        public static readonly float ConeBaseRadiusDefault = 1f;
        public static readonly float ConeTopRadiusDefault = 0.4f;
        public static readonly float ConeHeightDefault = 1f;
        public static readonly float TorusRadiusMinorDefault = 0.4f;
        public static readonly float TorusRadiusMajorDefault = 1f;
        public static readonly int ShapeSpreadTypeDefault = 0;
        public static readonly float ShapeSpreadDefault = 0f;
        public static readonly float ShapeSpreadSpeedDefault = 1f;
        
        public static readonly float StartGravityModifierMinDefault = 0f;
        public static readonly float StartGravityModifierMaxDefault = 0f;
        public static readonly Vector2 StartVelocityMinDefault = new(0f, 0f);
        public static readonly Vector2 StartVelocityMaxDefault = new(0f, 0f);
        public static readonly float StartAngularVelocityMinDefault = 0f;
        public static readonly float StartAngularVelocityMaxDefault = 0f;
        public static readonly Vector3 OrbitalVelocityDefault = new(0f, 0f, 0f);
        public static readonly Vector2 LinearVelocityDefault = new(0f, 0f);
        public static readonly Vector3 OrbitalCenterOffsetDefault = new(0f, 0f, 0f);
        public static readonly float VelocitySpeedModifierDefault = 1f;
        public static readonly Vector2 LinearForceDefault = new(0f, 0f);
        
        public static readonly Vector2 CollisionPositionDefault = new(0f, 0f);
        public static readonly float CollisionRotationDefault = 0f;
        public static readonly Vector2 CollisionScaleDefault = new(1f, 1f);
        public static readonly bool HasCollisionDefault = false;
        
        public static readonly Color ColorADefault = Color.red;
        public static readonly Color ColorBDefault = Color.white;
        public static readonly int ColorTypeDefault = 0;
        public static readonly Gradient GradientDefault = new();
        public static readonly Vector2 ColorBySpeedRangeDefault = new(1.3f, 2f);
        
        public static readonly Vector2 ScaleADefault = new(1f, 1f);
        public static readonly Vector2 ScaleBDefault = new(1f, 1f);
        public static readonly int ScaleTypeDefault = 0;
        public static readonly AnimationCurve ScaleCurveXDefault = new(new Keyframe(0f, 0f), new Keyframe(1f, 1f));
        public static readonly AnimationCurve ScaleCurveYDefault = new(new Keyframe(0f, 0f), new Keyframe(1f, 1f));
        public static readonly Vector2 ScaleBySpeedRangeDefault = new(0f, 1f);
        
        public static readonly float AngleADefault = 0f;
        public static readonly float AngleBDefault = 0f;
        public static readonly int AngleTypeDefault = 0;
        public static readonly AnimationCurve AngleCurveDefault = new(new Keyframe(0f, 0f), new Keyframe(1f, 1f));
        public static readonly Vector2 AngleBySpeedRangeDefault = new(0f, 1f);
        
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