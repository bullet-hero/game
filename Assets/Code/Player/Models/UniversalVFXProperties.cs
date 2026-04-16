using System.Runtime.InteropServices;
using BH.Shared.Collections;
using Core.Models.Values;
using Core.Utils;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace BH.Player.Models
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public struct UniversalVFXProperties
    {
        [FieldOffset(Offset_Color_Gradient)] public GradientState Color_Gradient; // 160 bytes
        
        [FieldOffset(Offset_Scale_CurveX)] public CurveState Scale_CurveX; // 128 bytes
        [FieldOffset(Offset_Scale_CurveY)] public CurveState Scale_CurveY; // 128 bytes
        [FieldOffset(Offset_Angle_Curve)]  public CurveState Angle_Curve; // 128 bytes
        
        [FieldOffset(Offset_Color_A)]                    public Color Color_A; // 16 bytes
        [FieldOffset(Offset_Color_B)]                    public Color Color_B; // 16 bytes
        [FieldOffset(Offset_Forces_OrbitalVelocity)]     public Vector3 Forces_OrbitalVelocity; // 12 bytes + 4 padding
        [FieldOffset(Offset_Forces_OrbitalCenterOffset)] public Vector3 Forces_OrbitalCenterOffset; // 12 bytes + 4 padding
        
        [FieldOffset(Offset_Mask)]                    public FixedBitArray64 Mask; // 8 bytes
        [FieldOffset(Offset_Core_LifetimeBounds)]     public Vector2 Core_LifetimeBounds; // 8 bytes
        [FieldOffset(Offset_Core_ParticlePivot)]      public Vector2 Core_ParticlePivot; // 8 bytes
        [FieldOffset(Offset_Shape_LineStart)]         public Vector2 Shape_LineStart; // 8 bytes
        [FieldOffset(Offset_Shape_LineEnd)]           public Vector2 Shape_LineEnd; // 8 bytes
        [FieldOffset(Offset_Forces_StartVelocityMin)] public Vector2 Forces_StartVelocityMin; // 8 bytes
        [FieldOffset(Offset_Forces_StartVelocityMax)] public Vector2 Forces_StartVelocityMax; // 8 bytes
        [FieldOffset(Offset_Forces_LinearVelocity)]   public Vector2 Forces_LinearVelocity; // 8 bytes
        [FieldOffset(Offset_Forces_LinearForce)]      public Vector2 Forces_LinearForce; // 8 bytes
        [FieldOffset(Offset_Collision_Position)]      public Vector2 Collision_Position; // 8 bytes
        [FieldOffset(Offset_Collision_Scale)]         public Vector2 Collision_Scale; // 8 bytes
        [FieldOffset(Offset_Color_BySpeedRange)]      public Vector2 Color_BySpeedRange; // 8 bytes
        [FieldOffset(Offset_Scale_A)]                 public Vector2 Scale_A; // 8 bytes
        [FieldOffset(Offset_Scale_B)]                 public Vector2 Scale_B; // 8 bytes
        [FieldOffset(Offset_Scale_BySpeedRange)]      public Vector2 Scale_BySpeedRange; // 8 bytes
        [FieldOffset(Offset_Angle_BySpeedRange)]      public Vector2 Angle_BySpeedRange; // 8 bytes
        
        [FieldOffset(Offset_Core_ParticleCount)]             public uint Core_ParticleCount; // 4 bytes
        [FieldOffset(Offset_Core_ParticleTextureIndex)]      public int Core_ParticleTextureIndex; // 4 bytes
        [FieldOffset(Offset_Shape_Type)]                     public int Shape_Type; // 4 bytes
        [FieldOffset(Offset_Shape_CircleRadius)]             public float Shape_CircleRadius; // 4 bytes
        [FieldOffset(Offset_Shape_Arc)]                      public float Shape_Arc; // 4 bytes
        [FieldOffset(Offset_Shape_CircleThickness)]          public float Shape_CircleThickness; // 4 bytes
        [FieldOffset(Offset_Shape_ConeBaseRadius)]           public float Shape_ConeBaseRadius; // 4 bytes
        [FieldOffset(Offset_Shape_ConeTopRadius)]            public float Shape_ConeTopRadius; // 4 bytes
        [FieldOffset(Offset_Shape_ConeHeight)]               public float Shape_ConeHeight; // 4 bytes
        [FieldOffset(Offset_Shape_TorusRadiusMinor)]         public float Shape_TorusRadiusMinor; // 4 bytes
        [FieldOffset(Offset_Shape_TorusRadiusMajor)]         public float Shape_TorusRadiusMajor; // 4 bytes
        [FieldOffset(Offset_ShapeSpread_Type)]               public int ShapeSpread_Type; // 4 bytes
        [FieldOffset(Offset_ShapeSpread_Spread)]             public float ShapeSpread_Spread; // 4 bytes
        [FieldOffset(Offset_ShapeSpread_Speed)]              public float ShapeSpread_Speed; // 4 bytes
        [FieldOffset(Offset_Forces_StartGravityMin)]         public float Forces_StartGravityMin; // 4 bytes
        [FieldOffset(Offset_Forces_StartGravityMax)]         public float Forces_StartGravityMax; // 4 bytes
        [FieldOffset(Offset_Forces_StartAngularVelocityMin)] public float Forces_StartAngularVelocityMin; // 4 bytes
        [FieldOffset(Offset_Forces_StartAngularVelocityMax)] public float Forces_StartAngularVelocityMax; // 4 bytes
        [FieldOffset(Offset_Forces_VelocitySpeed)]           public float Forces_VelocitySpeed; // 4 bytes
        [FieldOffset(Offset_Collision_Rotation)]             public float Collision_Rotation; // 4 bytes
        [FieldOffset(Offset_Color_Type)]                     public int Color_Type; // 4 bytes
        [FieldOffset(Offset_Scale_Type)]                     public int Scale_Type; // 4 bytes
        [FieldOffset(Offset_Angle_A)]                        public float Angle_A; // 4 bytes
        [FieldOffset(Offset_Angle_B)]                        public float Angle_B; // 4 bytes
        [FieldOffset(Offset_Angle_Type)]                     public int Angle_Type; // 4 bytes
        
        [FieldOffset(Offset_Core_Loop)]     public bool Core_Loop; // 1 byte
        [FieldOffset(Offset_Collision_Has)] public bool Collision_Has; // 1 byte
        
        // ----------------------------------------------------------------------------------------
        // Offsets
        // ----------------------------------------------------------------------------------------

        private const int Offset_Color_Gradient = GradientState.ByteSize * 0;
        private const int OffsetEnd160 =          GradientState.ByteSize * 1;
        
        private const int Offset_Scale_CurveX = OffsetEnd160 + CurveState.ByteSize * 0;
        private const int Offset_Scale_CurveY = OffsetEnd160 + CurveState.ByteSize * 1;
        private const int Offset_Angle_Curve =  OffsetEnd160 + CurveState.ByteSize * 2;
        private const int OffsetEnd128 =        OffsetEnd160 + CurveState.ByteSize * 3;
        
        private const int Offset_Color_A =                    OffsetEnd128 + 16 * 0;
        private const int Offset_Color_B =                    OffsetEnd128 + 16 * 1;
        private const int Offset_Forces_OrbitalVelocity =     OffsetEnd128 + 16 * 2;
        private const int Offset_Forces_OrbitalCenterOffset = OffsetEnd128 + 16 * 3;
        private const int OffsetEnd16 =                       OffsetEnd128 + 16 * 4;
        
        private const int Offset_Mask =                    OffsetEnd16 + 8 * 00;
        private const int Offset_Core_LifetimeBounds =     OffsetEnd16 + 8 * 01;
        private const int Offset_Core_ParticlePivot =      OffsetEnd16 + 8 * 02;
        private const int Offset_Shape_LineStart =         OffsetEnd16 + 8 * 03;
        private const int Offset_Shape_LineEnd =           OffsetEnd16 + 8 * 04;
        private const int Offset_Forces_StartVelocityMin = OffsetEnd16 + 8 * 05;
        private const int Offset_Forces_StartVelocityMax = OffsetEnd16 + 8 * 06;
        private const int Offset_Forces_LinearVelocity =   OffsetEnd16 + 8 * 07;
        private const int Offset_Forces_LinearForce =      OffsetEnd16 + 8 * 08;
        private const int Offset_Collision_Position =      OffsetEnd16 + 8 * 09;
        private const int Offset_Collision_Scale =         OffsetEnd16 + 8 * 10;
        private const int Offset_Color_BySpeedRange =      OffsetEnd16 + 8 * 11;
        private const int Offset_Scale_A =                 OffsetEnd16 + 8 * 12;
        private const int Offset_Scale_B =                 OffsetEnd16 + 8 * 13;
        private const int Offset_Scale_BySpeedRange =      OffsetEnd16 + 8 * 14;
        private const int Offset_Angle_BySpeedRange =      OffsetEnd16 + 8 * 15;
        private const int OffsetEnd8 =                     OffsetEnd16 + 8 * 16;
        
        private const int Offset_Core_ParticleCount =             OffsetEnd8 + 4 * 00;
        private const int Offset_Core_ParticleTextureIndex =      OffsetEnd8 + 4 * 01;
        private const int Offset_Shape_Type =                     OffsetEnd8 + 4 * 02;
        private const int Offset_Shape_CircleRadius =             OffsetEnd8 + 4 * 03;
        private const int Offset_Shape_Arc =                      OffsetEnd8 + 4 * 04;
        private const int Offset_Shape_CircleThickness =          OffsetEnd8 + 4 * 05;
        private const int Offset_Shape_ConeBaseRadius =           OffsetEnd8 + 4 * 06;
        private const int Offset_Shape_ConeTopRadius =            OffsetEnd8 + 4 * 07;
        private const int Offset_Shape_ConeHeight =               OffsetEnd8 + 4 * 08;
        private const int Offset_Shape_TorusRadiusMinor =         OffsetEnd8 + 4 * 09;
        private const int Offset_Shape_TorusRadiusMajor =         OffsetEnd8 + 4 * 10;
        private const int Offset_ShapeSpread_Type =               OffsetEnd8 + 4 * 11;
        private const int Offset_ShapeSpread_Spread =             OffsetEnd8 + 4 * 12;
        private const int Offset_ShapeSpread_Speed =              OffsetEnd8 + 4 * 13;
        private const int Offset_Forces_StartGravityMin =         OffsetEnd8 + 4 * 14;
        private const int Offset_Forces_StartGravityMax =         OffsetEnd8 + 4 * 15;
        private const int Offset_Forces_StartAngularVelocityMin = OffsetEnd8 + 4 * 16;
        private const int Offset_Forces_StartAngularVelocityMax = OffsetEnd8 + 4 * 17;
        private const int Offset_Forces_VelocitySpeed =           OffsetEnd8 + 4 * 18;
        private const int Offset_Collision_Rotation =             OffsetEnd8 + 4 * 19;
        private const int Offset_Color_Type =                     OffsetEnd8 + 4 * 20;
        private const int Offset_Scale_Type =                     OffsetEnd8 + 4 * 21;
        private const int Offset_Angle_A =                        OffsetEnd8 + 4 * 22;
        private const int Offset_Angle_B =                        OffsetEnd8 + 4 * 23;
        private const int Offset_Angle_Type =                     OffsetEnd8 + 4 * 24;
        private const int OffsetEnd4 =                            OffsetEnd8 + 4 * 25;
        
        private const int Offset_Core_Loop =     OffsetEnd4 + 1 * 0;
        private const int Offset_Collision_Has = OffsetEnd4 + 1 * 1;
        private const int OffsetEnd1 =           OffsetEnd4 + 1 * 2;
        
        public const int ByteSize = OffsetEnd1 + 10; // 10 padding
        
        public static readonly int[] Offsets;
        public static readonly int[] Data2Property;
        public static readonly int[] Property2Data;
        
        static UniversalVFXProperties()
        {
            Offsets = new int[EffectShaderStatic.UserPropertyCount];
            Data2Property = new int[EffectShaderStatic.UserPropertyCount];
            Property2Data = new int[EffectShaderStatic.UserPropertyCount];
            SetElements();
        }

        public static unsafe T GetData<T>(ref UniversalVFXProperties properties, int propertyIndex) where T : unmanaged
        {
            var dataIndex = Property2Data[propertyIndex];
            var offset = Offsets[dataIndex];
            fixed (UniversalVFXProperties* ptr = &properties)
            {
                var offsetPtr = (byte*)ptr + offset; // move pointer to property
                return *(T*)offsetPtr; // reinterpret to pointer on necessary type
            }
        }

        private static void SetElements()
        {
            // 384
            Add(00, Offset_Color_Gradient, EffectShaderStatic.Index_Gradient);
            
            // 192
            Add(01, Offset_Scale_CurveX, EffectShaderStatic.Index_ScaleCurveX);
            Add(02, Offset_Scale_CurveY, EffectShaderStatic.Index_ScaleCurveY);
            Add(03, Offset_Angle_Curve, EffectShaderStatic.Index_AngleCurve);
            
            // 16
            Add(04, Offset_Color_A, EffectShaderStatic.Index_ColorA);
            Add(05, Offset_Color_B, EffectShaderStatic.Index_ColorB);
            Add(06, Offset_Forces_OrbitalVelocity, EffectShaderStatic.Index_OrbitalVelocity);
            Add(07, Offset_Forces_OrbitalCenterOffset, EffectShaderStatic.Index_OrbitalCenterOffset);
            
            // 8
            Add(08, Offset_Core_LifetimeBounds, EffectShaderStatic.Index_LifetimeBounds);
            Add(09, Offset_Core_ParticlePivot, EffectShaderStatic.Index_Pivot);
            Add(10, Offset_Shape_LineStart, EffectShaderStatic.Index_LineStart);
            Add(11, Offset_Shape_LineEnd, EffectShaderStatic.Index_LineEnd);
            Add(12, Offset_Forces_StartVelocityMin, EffectShaderStatic.Index_StartVelocityMin);
            Add(13, Offset_Forces_StartVelocityMax, EffectShaderStatic.Index_StartVelocityMax);
            Add(14, Offset_Forces_LinearVelocity, EffectShaderStatic.Index_LinearVelocity);
            Add(15, Offset_Forces_LinearForce, EffectShaderStatic.Index_LinearForce);
            Add(16, Offset_Collision_Position, EffectShaderStatic.Index_CollisionPosition);
            Add(17, Offset_Collision_Scale, EffectShaderStatic.Index_CollisionScale);
            Add(18, Offset_Color_BySpeedRange, EffectShaderStatic.Index_ColorBySpeedRange);
            Add(19, Offset_Scale_A, EffectShaderStatic.Index_ScaleA);
            Add(20, Offset_Scale_B, EffectShaderStatic.Index_ScaleB);
            Add(21, Offset_Scale_BySpeedRange, EffectShaderStatic.Index_ScaleBySpeedRange);
            Add(22, Offset_Angle_BySpeedRange, EffectShaderStatic.Index_AngleBySpeedRange);
            
            // 4
            Add(23, Offset_Core_ParticleCount, EffectShaderStatic.Index_ParticleCount);
            Add(24, Offset_Core_ParticleTextureIndex, EffectShaderStatic.Index_ParticleTexture);
            Add(25, Offset_Shape_Type, EffectShaderStatic.Index_ShapeType);
            Add(26, Offset_Shape_CircleRadius, EffectShaderStatic.Index_CircleRadius);
            Add(27, Offset_Shape_Arc, EffectShaderStatic.Index_ShapeArc);
            Add(28, Offset_Shape_CircleThickness, EffectShaderStatic.Index_CircleThickness);
            Add(29, Offset_Shape_ConeBaseRadius, EffectShaderStatic.Index_ConeBaseRadius);
            Add(30, Offset_Shape_ConeTopRadius, EffectShaderStatic.Index_ConeTopRadius);
            Add(31, Offset_Shape_ConeHeight, EffectShaderStatic.Index_ConeHeight);
            Add(32, Offset_Shape_TorusRadiusMinor, EffectShaderStatic.Index_TorusRadiusMinor);
            Add(33, Offset_Shape_TorusRadiusMajor, EffectShaderStatic.Index_TorusRadiusMajor);
            Add(34, Offset_ShapeSpread_Type, EffectShaderStatic.Index_ShapeSpreadType);
            Add(35, Offset_ShapeSpread_Spread, EffectShaderStatic.Index_ShapeSpread);
            Add(36, Offset_ShapeSpread_Speed, EffectShaderStatic.Index_ShapeSpreadSpeed);
            Add(37, Offset_Forces_StartGravityMin, EffectShaderStatic.Index_StartGravityMin);
            Add(38, Offset_Forces_StartGravityMax, EffectShaderStatic.Index_StartGravityMax);
            Add(39, Offset_Forces_StartAngularVelocityMin, EffectShaderStatic.Index_StartAngularVelocityMin);
            Add(40, Offset_Forces_StartAngularVelocityMax, EffectShaderStatic.Index_StartAngularVelocityMax);
            Add(41, Offset_Forces_VelocitySpeed, EffectShaderStatic.Index_VelocitySpeed);
            Add(42, Offset_Collision_Rotation, EffectShaderStatic.Index_CollisionRotation);
            Add(43, Offset_Color_Type, EffectShaderStatic.Index_ColorType);
            Add(44, Offset_Scale_Type, EffectShaderStatic.Index_ScaleType);
            Add(45, Offset_Angle_A, EffectShaderStatic.Index_AngleA);
            Add(46, Offset_Angle_B, EffectShaderStatic.Index_AngleB);
            Add(47, Offset_Angle_Type, EffectShaderStatic.Index_AngleType);
            
            // 1
            Add(48, Offset_Core_Loop, EffectShaderStatic.Index_Loop);
            Add(49, Offset_Collision_Has, EffectShaderStatic.Index_HasCollision);
        }
        private static void Add(int dataIndex, int offset, int propertyIndex)
        {
            Offsets[dataIndex] = offset;
            Data2Property[dataIndex] = propertyIndex;
            Property2Data[propertyIndex] = dataIndex;
        }
    }
}