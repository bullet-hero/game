using System.Runtime.InteropServices;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using UnityEngine;
using UnityEngine.Assertions;

// ReSharper disable InconsistentNaming

namespace BH.GamePlayer.Models.Effects
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public struct EffectProperties
    {
        [FieldOffset(Offset_Core_ParticleTextureUV)]     public Vector4 Core_ParticleTextureUV; // 16 bytes
        [FieldOffset(Offset_Color_A)]                    public Color Color_A; // 16 bytes
        [FieldOffset(Offset_Color_B)]                    public Color Color_B; // 16 bytes
        [FieldOffset(Offset_Forces_OrbitalVelocity)]     public Vector3 Forces_OrbitalVelocity; // 12 bytes + 4 padding
        [FieldOffset(Offset_Forces_OrbitalCenterOffset)] public Vector3 Forces_OrbitalCenterOffset; // 12 bytes + 4 padding
        [FieldOffset(Offset_Core_ParticleShapeId)]       public ShapeId Core_ParticleShapeId; // 16 bytes (Guid)
        
        [FieldOffset(Offset_Mask)]                    public FixedBitArray64 Mask; // 8 bytes
        [FieldOffset(Offset_Core_LifetimeBounds)]     public Vector2 Core_LifetimeBounds; // 8 bytes
        [FieldOffset(Offset_Core_ParticlePivot)]      public Vector2 Core_ParticlePivot; // 8 bytes
        [FieldOffset(Offset_Shape_LineStart)]         public Vector2 Shape_LineStart; // 8 bytes
        [FieldOffset(Offset_Shape_LineEnd)]           public Vector2 Shape_LineEnd; // 8 bytes
        [FieldOffset(Offset_Shape_BoxSize)]           public Vector2 Shape_BoxSize; // 8 bytes
        [FieldOffset(Offset_Forces_StartVelocityMin)] public Vector2 Forces_StartVelocityMin; // 8 bytes
        [FieldOffset(Offset_Forces_StartVelocityMax)] public Vector2 Forces_StartVelocityMax; // 8 bytes
        [FieldOffset(Offset_Forces_LinearVelocity)]   public Vector2 Forces_LinearVelocity; // 8 bytes
        [FieldOffset(Offset_Forces_LinearForce)]      public Vector2 Forces_LinearForce; // 8 bytes
        [FieldOffset(Offset_Color_BySpeedRange)]      public Vector2 Color_BySpeedRange; // 8 bytes
        [FieldOffset(Offset_Scale_A)]                 public Vector2 Scale_A; // 8 bytes
        [FieldOffset(Offset_Scale_B)]                 public Vector2 Scale_B; // 8 bytes
        [FieldOffset(Offset_Scale_BySpeedRange)]      public Vector2 Scale_BySpeedRange; // 8 bytes
        [FieldOffset(Offset_Angle_BySpeedRange)]      public Vector2 Angle_BySpeedRange; // 8 bytes
        
        [FieldOffset(Offset_Core_ParticleCount)]             public uint Core_ParticleCount; // 4 bytes
        [FieldOffset(Offset_Core_TextureResourceId)]         public TextureResourceId Core_TextureResourceId; // 4 bytes
        [FieldOffset(Offset_Shape_CircleRadius)]             public float Shape_CircleRadius; // 4 bytes
        [FieldOffset(Offset_Shape_Arc)]                      public float Shape_Arc; // 4 bytes
        [FieldOffset(Offset_Shape_CircleThickness)]          public float Shape_CircleThickness; // 4 bytes
        [FieldOffset(Offset_Shape_ConeBaseRadius)]           public float Shape_ConeBaseRadius; // 4 bytes
        [FieldOffset(Offset_Shape_ConeTopRadius)]            public float Shape_ConeTopRadius; // 4 bytes
        [FieldOffset(Offset_Shape_ConeHeight)]               public float Shape_ConeHeight; // 4 bytes
        [FieldOffset(Offset_Shape_TorusRadiusMinor)]         public float Shape_TorusRadiusMinor; // 4 bytes
        [FieldOffset(Offset_Shape_TorusRadiusMajor)]         public float Shape_TorusRadiusMajor; // 4 bytes
        [FieldOffset(Offset_ShapeSpread_Spread)]             public float ShapeSpread_Spread; // 4 bytes
        [FieldOffset(Offset_ShapeSpread_Speed)]              public float ShapeSpread_Speed; // 4 bytes
        [FieldOffset(Offset_Forces_StartGravityMin)]         public float Forces_StartGravityMin; // 4 bytes
        [FieldOffset(Offset_Forces_StartGravityMax)]         public float Forces_StartGravityMax; // 4 bytes
        [FieldOffset(Offset_Forces_StartAngularVelocityMin)] public float Forces_StartAngularVelocityMin; // 4 bytes
        [FieldOffset(Offset_Forces_StartAngularVelocityMax)] public float Forces_StartAngularVelocityMax; // 4 bytes
        [FieldOffset(Offset_Forces_VelocitySpeed)]           public float Forces_VelocitySpeed; // 4 bytes
        [FieldOffset(Offset_Angle_A)]                        public float Angle_A; // 4 bytes
        [FieldOffset(Offset_Angle_B)]                        public float Angle_B; // 4 bytes
        
        [FieldOffset(Offset_Shape_Type)]       public byte Shape_Type; // 1 byte
        [FieldOffset(Offset_ShapeSpread_Type)] public byte ShapeSpread_Type; // 1 byte
        [FieldOffset(Offset_Color_Type)]       public byte Color_Type; // 1 byte
        [FieldOffset(Offset_Scale_Type)]       public byte Scale_Type; // 1 byte
        [FieldOffset(Offset_Angle_Type)]       public byte Angle_Type; // 1 byte
        [FieldOffset(Offset_Core_Loop)]        public bool Core_Loop; // 1 byte
        [FieldOffset(Offset_Core_IsLocal)]     public bool Core_IsLocal; // 1 byte
        [FieldOffset(Offset_Core_Render)]      public bool Core_Render; // 1 byte
        
        // ----------------------------------------------------------------------------------------
        // Offsets
        // ----------------------------------------------------------------------------------------

        // The four 128-byte curve/gradient fields that used to open this struct are gone - they
        // are content, they now live in Core's EffectCurveRegistry as real AnimationCurve/Gradient
        // objects, and carrying them here cost 512 of the struct's 800 bytes to move data that
        // cannot change without moving EffectControlData.StateVersion. Their property indexes still
        // exist (they still name a graph parameter); they simply address nothing in here - see
        // NoData below.
        private const int OffsetStart = 0;
        
        private const int Offset_Core_ParticleTextureUV =     OffsetStart + 16 * 0;
        private const int Offset_Color_A =                    OffsetStart + 16 * 1;
        private const int Offset_Color_B =                    OffsetStart + 16 * 2;
        private const int Offset_Forces_OrbitalVelocity =     OffsetStart + 16 * 3;
        private const int Offset_Forces_OrbitalCenterOffset = OffsetStart + 16 * 4;
        private const int Offset_Core_ParticleShapeId =       OffsetStart + 16 * 5;
        private const int OffsetEnd16 =                       OffsetStart + 16 * 6;
        
        private const int Offset_Mask =                    OffsetEnd16 + 8 * 00;
        private const int Offset_Core_LifetimeBounds =     OffsetEnd16 + 8 * 01;
        private const int Offset_Core_ParticlePivot =      OffsetEnd16 + 8 * 02;
        private const int Offset_Shape_LineStart =         OffsetEnd16 + 8 * 03;
        private const int Offset_Shape_LineEnd =           OffsetEnd16 + 8 * 04;
        private const int Offset_Shape_BoxSize =           OffsetEnd16 + 8 * 05;
        private const int Offset_Forces_StartVelocityMin = OffsetEnd16 + 8 * 06;
        private const int Offset_Forces_StartVelocityMax = OffsetEnd16 + 8 * 07;
        private const int Offset_Forces_LinearVelocity =   OffsetEnd16 + 8 * 08;
        private const int Offset_Forces_LinearForce =      OffsetEnd16 + 8 * 09;
        private const int Offset_Color_BySpeedRange =      OffsetEnd16 + 8 * 10;
        private const int Offset_Scale_A =                 OffsetEnd16 + 8 * 11;
        private const int Offset_Scale_B =                 OffsetEnd16 + 8 * 12;
        private const int Offset_Scale_BySpeedRange =      OffsetEnd16 + 8 * 13;
        private const int Offset_Angle_BySpeedRange =      OffsetEnd16 + 8 * 14;
        private const int OffsetEnd8 =                     OffsetEnd16 + 8 * 15;
        
        private const int Offset_Core_ParticleCount =             OffsetEnd8 + 4 * 00;
        private const int Offset_Core_TextureResourceId =         OffsetEnd8 + 4 * 01;
        private const int Offset_Shape_CircleRadius =             OffsetEnd8 + 4 * 02;
        private const int Offset_Shape_Arc =                      OffsetEnd8 + 4 * 03;
        private const int Offset_Shape_CircleThickness =          OffsetEnd8 + 4 * 04;
        private const int Offset_Shape_ConeBaseRadius =           OffsetEnd8 + 4 * 05;
        private const int Offset_Shape_ConeTopRadius =            OffsetEnd8 + 4 * 06;
        private const int Offset_Shape_ConeHeight =               OffsetEnd8 + 4 * 07;
        private const int Offset_Shape_TorusRadiusMinor =         OffsetEnd8 + 4 * 08;
        private const int Offset_Shape_TorusRadiusMajor =         OffsetEnd8 + 4 * 09;
        private const int Offset_ShapeSpread_Spread =             OffsetEnd8 + 4 * 10;
        private const int Offset_ShapeSpread_Speed =              OffsetEnd8 + 4 * 11;
        private const int Offset_Forces_StartGravityMin =         OffsetEnd8 + 4 * 12;
        private const int Offset_Forces_StartGravityMax =         OffsetEnd8 + 4 * 13;
        private const int Offset_Forces_StartAngularVelocityMin = OffsetEnd8 + 4 * 14;
        private const int Offset_Forces_StartAngularVelocityMax = OffsetEnd8 + 4 * 15;
        private const int Offset_Forces_VelocitySpeed =           OffsetEnd8 + 4 * 16;
        private const int Offset_Angle_A =                        OffsetEnd8 + 4 * 17;
        private const int Offset_Angle_B =                        OffsetEnd8 + 4 * 18;
        private const int OffsetEnd4 =                            OffsetEnd8 + 4 * 19;
        
        private const int Offset_Shape_Type =       OffsetEnd4 + 1 * 0;
        private const int Offset_ShapeSpread_Type = OffsetEnd4 + 1 * 1;
        private const int Offset_Color_Type =       OffsetEnd4 + 1 * 2;
        private const int Offset_Scale_Type =       OffsetEnd4 + 1 * 3;
        private const int Offset_Angle_Type =       OffsetEnd4 + 1 * 4;
        private const int Offset_Core_Loop =        OffsetEnd4 + 1 * 5;
        private const int Offset_Core_IsLocal =     OffsetEnd4 + 1 * 6;
        private const int Offset_Core_Render =      OffsetEnd4 + 1 * 7;
        private const int OffsetEnd1 =              OffsetEnd4 + 1 * 8;
        
        public const int ByteSize = OffsetEnd1 + 4; // 4 padding
        
        // Not every property index addresses a field in here any more: a curve or a gradient is a
        // managed object living in Core's EffectCurveRegistry, so its index has no data slot. Zero
        // cannot say that - it is a real dataIndex - and leaving those four entries at the default
        // would silently reinterpret whatever sits at offset 0 as a curve. Hence a sentinel, and a
        // check on the way in.

        /// <summary> Property2Data value for a property that has no slot in this struct. </summary>
        public const int NoData = -1;

        public static readonly int[] Offsets;
        public static readonly int[] Data2Property;
        public static readonly int[] Property2Data;

        static EffectProperties()
        {
            Offsets = new int[EffectGameStatic.UserPropertyCount];
            Data2Property = new int[EffectGameStatic.UserPropertyCount];
            Property2Data = new int[EffectGameStatic.UserPropertyCount];

            for (var propertyIndex = 0; propertyIndex < Property2Data.Length; propertyIndex++)
                Property2Data[propertyIndex] = NoData;

            SetElements();
        }

        /// <summary> Does this property have a slot in this struct at all? False for the curve and
        /// gradient properties, which live in EffectCurveRegistry instead. </summary>
        public static bool HasData(int propertyIndex) => Property2Data[propertyIndex] != NoData;

        public static unsafe T GetData<T>(ref EffectProperties properties, int propertyIndex) where T : unmanaged
        {
            var dataIndex = Property2Data[propertyIndex];
            Assert.AreNotEqual(NoData, dataIndex,
                $"Property {propertyIndex} has no data in {nameof(EffectProperties)} - " +
                "curves and gradients live in EffectCurveRegistry");

            var offset = Offsets[dataIndex];
            fixed (EffectProperties* ptr = &properties)
            {
                var offsetPtr = (byte*)ptr + offset; // move pointer to property
                return *(T*)offsetPtr; // reinterpret to pointer on necessary type
            }
        }

        private static void SetElements()
        {
            // 16
            Add(00, Offset_Core_ParticleTextureUV, EffectGameStatic.Index_ParticleTextureUV);
            Add(01, Offset_Color_A, EffectGameStatic.Index_ColorA);
            Add(02, Offset_Color_B, EffectGameStatic.Index_ColorB);
            Add(03, Offset_Forces_OrbitalVelocity, EffectGameStatic.Index_OrbitalVelocity);
            Add(04, Offset_Forces_OrbitalCenterOffset, EffectGameStatic.Index_OrbitalCenterOffset);
            Add(05, Offset_Core_ParticleShapeId, EffectGameStatic.Index_ParticleMesh);

            // 8
            Add(06, Offset_Core_LifetimeBounds, EffectGameStatic.Index_LifetimeBounds);
            Add(07, Offset_Core_ParticlePivot, EffectGameStatic.Index_Pivot);
            Add(08, Offset_Shape_LineStart, EffectGameStatic.Index_LineStart);
            Add(09, Offset_Shape_LineEnd, EffectGameStatic.Index_LineEnd);
            Add(10, Offset_Shape_BoxSize, EffectGameStatic.Index_BoxSize);
            Add(11, Offset_Forces_StartVelocityMin, EffectGameStatic.Index_StartVelocityMin);
            Add(12, Offset_Forces_StartVelocityMax, EffectGameStatic.Index_StartVelocityMax);
            Add(13, Offset_Forces_LinearVelocity, EffectGameStatic.Index_LinearVelocity);
            Add(14, Offset_Forces_LinearForce, EffectGameStatic.Index_LinearForce);
            Add(15, Offset_Color_BySpeedRange, EffectGameStatic.Index_ColorBySpeedRange);
            Add(16, Offset_Scale_A, EffectGameStatic.Index_ScaleA);
            Add(17, Offset_Scale_B, EffectGameStatic.Index_ScaleB);
            Add(18, Offset_Scale_BySpeedRange, EffectGameStatic.Index_ScaleBySpeedRange);
            Add(19, Offset_Angle_BySpeedRange, EffectGameStatic.Index_AngleBySpeedRange);

            // 4
            Add(20, Offset_Core_ParticleCount, EffectGameStatic.Index_ParticleCount);
            Add(21, Offset_Core_TextureResourceId, EffectGameStatic.Index_ParticleTexture);
            Add(22, Offset_Shape_CircleRadius, EffectGameStatic.Index_CircleRadius);
            Add(23, Offset_Shape_Arc, EffectGameStatic.Index_ShapeArc);
            Add(24, Offset_Shape_CircleThickness, EffectGameStatic.Index_CircleThickness);
            Add(25, Offset_Shape_ConeBaseRadius, EffectGameStatic.Index_ConeBaseRadius);
            Add(26, Offset_Shape_ConeTopRadius, EffectGameStatic.Index_ConeTopRadius);
            Add(27, Offset_Shape_ConeHeight, EffectGameStatic.Index_ConeHeight);
            Add(28, Offset_Shape_TorusRadiusMinor, EffectGameStatic.Index_TorusRadiusMinor);
            Add(29, Offset_Shape_TorusRadiusMajor, EffectGameStatic.Index_TorusRadiusMajor);
            Add(30, Offset_ShapeSpread_Spread, EffectGameStatic.Index_ShapeSpread);
            Add(31, Offset_ShapeSpread_Speed, EffectGameStatic.Index_ShapeSpreadSpeed);
            Add(32, Offset_Forces_StartGravityMin, EffectGameStatic.Index_StartGravityMin);
            Add(33, Offset_Forces_StartGravityMax, EffectGameStatic.Index_StartGravityMax);
            Add(34, Offset_Forces_StartAngularVelocityMin, EffectGameStatic.Index_StartAngularVelocityMin);
            Add(35, Offset_Forces_StartAngularVelocityMax, EffectGameStatic.Index_StartAngularVelocityMax);
            Add(36, Offset_Forces_VelocitySpeed, EffectGameStatic.Index_VelocitySpeed);
            Add(37, Offset_Angle_A, EffectGameStatic.Index_AngleA);
            Add(38, Offset_Angle_B, EffectGameStatic.Index_AngleB);

            // 1
            Add(39, Offset_Shape_Type, EffectGameStatic.Index_ShapeType);
            Add(40, Offset_ShapeSpread_Type, EffectGameStatic.Index_ShapeSpreadType);
            Add(41, Offset_Color_Type, EffectGameStatic.Index_ColorType);
            Add(42, Offset_Scale_Type, EffectGameStatic.Index_ScaleType);
            Add(43, Offset_Angle_Type, EffectGameStatic.Index_AngleType);
            Add(44, Offset_Core_Loop, EffectGameStatic.Index_Loop);
            Add(45, Offset_Core_IsLocal, EffectGameStatic.Index_IsLocal);
            Add(46, Offset_Core_Render, EffectGameStatic.Index_Render);
        }
        private static void Add(int dataIndex, int offset, int propertyIndex)
        {
            Offsets[dataIndex] = offset;
            Data2Property[dataIndex] = propertyIndex;
            Property2Data[propertyIndex] = dataIndex;
        }
    }
}