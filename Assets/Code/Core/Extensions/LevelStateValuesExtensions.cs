using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.Shared;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BH.Core.Extensions
{
    public static class LevelStateValuesExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector2Value value) => new(value.X, value.Y);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MinToFloat2(this Vector2Rect value) => new(value.MinX, value.MinY);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MaxToFloat2(this Vector2Rect value) => new(value.MaxX, value.MaxY);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MinToFloat2(this Vector2RectStep value) => new(value.MinX, value.MinY);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MaxToFloat2(this Vector2RectStep value) => new(value.MaxX, value.MaxY);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CenterToFloat2(this Vector2Circle value) => new(value.X, value.Y);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Vector3Value value) => new(value.X, value.Y, value.Z);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MinToFloat3(this Vector3Rect value) => new(value.MinX, value.MinY, value.MinZ);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MaxToFloat3(this Vector3Rect value) => new(value.MaxX, value.MaxY, value.MaxZ);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MinToFloat3(this Vector3RectStep value) => new(value.MinX, value.MinY, value.MinZ);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MaxToFloat3(this Vector3RectStep value) => new(value.MaxX, value.MaxY, value.MaxZ);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 CenterToFloat3(this Vector3Circle value) => new(value.X, value.Y, value.Z);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Vector4Value value) => new(value.X, value.Y, value.Z, value.W);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MinToFloat4(this Vector4Rect value) => new(value.MinX, value.MinY, value.MinZ, value.MinW);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MaxToFloat4(this Vector4Rect value) => new(value.MaxX, value.MaxY, value.MaxZ, value.MaxW);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MinToFloat4(this Vector4RectStep value) => new(value.MinX, value.MinY, value.MinZ, value.MinW);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MaxToFloat4(this Vector4RectStep value) => new(value.MaxX, value.MaxY, value.MaxZ, value.MaxW);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 CenterToFloat4(this Vector4Circle value) => new(value.X, value.Y, value.Z, value.W);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Color4Value value) => new(value.R, value.G, value.B, value.A);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this Color4Value value) => new(value.R, value.G, value.B, value.A);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MinToFloat4(this Color4MinMax value) => new(value.MinR, value.MinG, value.MinB, value.MinA);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MaxToFloat4(this Color4MinMax value) => new(value.MaxR, value.MaxG, value.MaxB, value.MaxA);


        // alpha is not stored: any IColor3 is implicitly fully opaque (alpha = 1)
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Color3Value value) => new(value.R, value.G, value.B);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this Color3Value value) => new(value.R, value.G, value.B, 1f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MinToFloat3(this Color3MinMax value) => new(value.MinR, value.MinG, value.MinB);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MaxToFloat3(this Color3MinMax value) => new(value.MaxR, value.MaxG, value.MaxB);

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 IntensityToFloat2(this ShakeKey value) => new(value.IntensityX * value.Intensity, value.IntensityY * value.Intensity);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this UVKey value) => new(value.Tilling.X, value.Tilling.Y, value.Offset.X, value.Offset.Y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string ToStringItem(this IString value)
        {
            switch (value.GetModelType())
            {
                case StringType.Value:
                {
                    var valueValue = (StringValue)value;
                    return valueValue.Value;
                }
                case StringType.Localized:
                {
                    // TODO: match Application.systemLanguage (or a user-selected locale) once
                    // Unity Localization package integration lands - until then, fall back to the
                    // first authored entry (matching neither locale nor Unity Localization) rather
                    // than throwing, so a level/object with a Localized text doesn't crash on load
                    // just because full locale resolution isn't implemented yet.
                    var localizedValue = (StringLocalized)value;
                    return localizedValue.Strings.Count > 0 ? localizedValue.Strings[0].Value : string.Empty;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float GetFloat(this IFloat value)
        {
            switch (value.GetModelType())
            {
                case FloatType.Value:
                {
                    var floatValue = (FloatValue)value;
                    return floatValue.Value;
                }
                case FloatType.RandomMinMax:
                {
                    var floatRandomMinMax = (FloatMinMax)value;
                    var rect = math.lerp(floatRandomMinMax.Min, floatRandomMinMax.Max, Random.value);
                    return rect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var floatRandomMinMaxStep = (FloatMinMaxStep)value;
                    var rect = math.lerp(floatRandomMinMaxStep.Min, floatRandomMinMaxStep.Max, Random.value);
                    rect = BHMath.ClampStep(rect, floatRandomMinMaxStep.Min, floatRandomMinMaxStep.Max, floatRandomMinMaxStep.Step);
                    return rect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        public static int GetInt(this IInt value)
        {
            switch (value.GetModelType())
            {
                case IntType.Value:
                {
                    var intValue = (IntValue)value;
                    return intValue.Value;
                }
                case IntType.RandomMinMax:
                {
                    var randomMinMax = (IntMinMax)value;
                    var rect = (int)math.lerp(randomMinMax.Min, randomMinMax.Max, Random.value);
                    return rect;
                }
                case IntType.RandomMinMaxStep:
                {
                    var floatRandomMinMaxStep = (IntMinMaxStep)value;
                    var rect = (int)math.lerp(floatRandomMinMaxStep.Min, floatRandomMinMaxStep.Max, Random.value);
                    rect = (int)BHMath.ClampStep(rect, floatRandomMinMaxStep.Min, floatRandomMinMaxStep.Max, floatRandomMinMaxStep.Step);
                    return rect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static Vector2 GetVector2(this IVector2 value)
        {
            switch (value.GetModelType())
            {
                case VectorType.Value:
                {
                    var vectorValue = (Vector2Value)value;
                    return new Vector2(vectorValue.X, vectorValue.Y);
                }
                case VectorType.RandomRect:
                {
                    var randomRect = (Vector2Rect)value;
                    var xRect = math.lerp(randomRect.MinX, randomRect.MaxX, Random.value);
                    var yRect = math.lerp(randomRect.MinY, randomRect.MaxY, Random.value);
                    return new Vector2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var randomRectStep = (Vector2RectStep)value;
                    var xRect = math.lerp(randomRectStep.MinX, randomRectStep.MaxX, Random.value);
                    var yRect = math.lerp(randomRectStep.MinY, randomRectStep.MaxY, Random.value);
                    xRect = BHMath.ClampStep(xRect, randomRectStep.MinX, randomRectStep.MaxX, randomRectStep.Step);
                    yRect = BHMath.ClampStep(yRect, randomRectStep.MinY, randomRectStep.MaxY, randomRectStep.Step);
                    
                    return new Vector2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    var randomCircle = (Vector2Circle)value;
                    
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number. Not optimal, but random predicted
                    var distanceDistribution = Random.Range(-1f, 1f);
                    var distance = math.sqrt(distanceDistribution) * randomCircle.Radius;
                    
                    var angleRadians = Random.Range(-math.PI, math.PI);
                    var circlePoint = BHMath.PointInCircle(randomCircle.X, randomCircle.Y,
                        angleRadians, distance);
                    
                    return new Vector2(circlePoint.x, circlePoint.y);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static Vector3 GetVector3(this IVector3 value)
        {
            switch (value.GetModelType())
            {
                case VectorType.Value:
                {
                    var vectorValue = (Vector3Value)value;
                    return new Vector3(vectorValue.X, vectorValue.Y, vectorValue.Z);
                }
                case VectorType.RandomRect:
                {
                    var randomRect = (Vector3Rect)value;
                    var xRect = math.lerp(randomRect.MinX, randomRect.MaxX, Random.value);
                    var yRect = math.lerp(randomRect.MinY, randomRect.MaxY, Random.value);
                    var zRect = math.lerp(randomRect.MinZ, randomRect.MaxZ, Random.value);
                    return new Vector3(xRect, yRect, zRect);
                }
                case VectorType.RandomRectStep:
                {
                    var randomRectStep = (Vector3RectStep)value;
                    var xRect = math.lerp(randomRectStep.MinX, randomRectStep.MaxX, Random.value);
                    var yRect = math.lerp(randomRectStep.MinY, randomRectStep.MaxY, Random.value);
                    var zRect = math.lerp(randomRectStep.MinZ, randomRectStep.MaxZ, Random.value);
                    xRect = BHMath.ClampStep(xRect, randomRectStep.MinX, randomRectStep.MaxX, randomRectStep.Step);
                    yRect = BHMath.ClampStep(yRect, randomRectStep.MinY, randomRectStep.MaxY, randomRectStep.Step);
                    zRect = BHMath.ClampStep(zRect, randomRectStep.MinZ, randomRectStep.MaxZ, randomRectStep.Step);
                    
                    return new Vector3(xRect, yRect, zRect);
                }
                case VectorType.RandomCircle:
                {
                    const float sqrt3 = 1f / 3f;
                    var randomCircle = (Vector3Circle)value;
                    
                    var distance = math.pow(Random.value, sqrt3) * randomCircle.Radius;
                    
                    var pointX = Random.Range(-1f, 1f);
                    var pointY = Random.Range(-1f, 1f);
                    var pointZ = Random.Range(-1f, 1f);
                    var point = math.normalize(new float3(pointX, pointY, pointZ));
                    
                    return point * distance;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static Vector4 GetVector4(this IVector4 value)
        {
            switch (value.GetModelType())
            {
                case VectorType.Value:
                {
                    var vectorValue = (Vector4Value)value;
                    return new Vector4(vectorValue.X, vectorValue.Y, vectorValue.Z, vectorValue.W);
                }
                case VectorType.RandomRect:
                {
                    var randomRect = (Vector4Rect)value;
                    var xRect = math.lerp(randomRect.MinX, randomRect.MaxX, Random.value);
                    var yRect = math.lerp(randomRect.MinY, randomRect.MaxY, Random.value);
                    var zRect = math.lerp(randomRect.MinZ, randomRect.MaxZ, Random.value);
                    var wRect = math.lerp(randomRect.MinW, randomRect.MaxW, Random.value);
                    return new Vector4(xRect, yRect, zRect, wRect);
                }
                case VectorType.RandomRectStep:
                {
                    var randomRectStep = (Vector4RectStep)value;
                    var xRect = math.lerp(randomRectStep.MinX, randomRectStep.MaxX, Random.value);
                    var yRect = math.lerp(randomRectStep.MinY, randomRectStep.MaxY, Random.value);
                    var zRect = math.lerp(randomRectStep.MinZ, randomRectStep.MaxZ, Random.value);
                    var wRect = math.lerp(randomRectStep.MinW, randomRectStep.MaxW, Random.value);
                    xRect = BHMath.ClampStep(xRect, randomRectStep.MinX, randomRectStep.MaxX, randomRectStep.Step);
                    yRect = BHMath.ClampStep(yRect, randomRectStep.MinY, randomRectStep.MaxY, randomRectStep.Step);
                    zRect = BHMath.ClampStep(zRect, randomRectStep.MinZ, randomRectStep.MaxZ, randomRectStep.Step);
                    wRect = BHMath.ClampStep(wRect, randomRectStep.MinW, randomRectStep.MaxW, randomRectStep.Step);
                    
                    return new Vector4(xRect, yRect, zRect, wRect);
                }
                case VectorType.RandomCircle:
                {
                    const float sqrt4 = 1f / 4f;
                    var randomCircle = (Vector4Circle)value;
                    
                    var distance = math.pow(Random.value, sqrt4) * randomCircle.Radius;
                    
                    var pointX = Random.Range(-1f, 1f);
                    var pointY = Random.Range(-1f, 1f);
                    var pointZ = Random.Range(-1f, 1f);
                    var pointW = Random.Range(-1f, 1f);
                    var point = math.normalize(new float4(pointX, pointY, pointZ, pointW));
                    
                    return point * distance;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        // ==================== State -> Value (reverse of Vector2State/Vector3State/FloatState's
        // own IVector2/IVector3/IFloat constructors) - needed wherever a non-keyframed *State
        // field (EffectCoreState.lifetimeBounds, EffectForcesState.startGravityMin, ...) is
        // round-tripped back into an editable SDK Value for the in-game level editor's inspector
        // (Vector2ValueView/FloatValueView/Vector3ValueView bind to IVector2/IFloat/IVector3, not
        // to the flat State structs directly). Unlike GetFloat/GetVector2/... above (which RESOLVE
        // a tagged value into a single concrete number for gameplay), these PRESERVE the tag
        // (Value/RandomRect[Step]/RandomCircle, Value/RandomMinMax[Step]) so editing doesn't
        // collapse a RandomMinMax author intent down to a single baked number. ====================

        public static IFloat ToIFloat(this FloatState state)
        {
            switch (state.GetStateType())
            {
                case FloatType.Value: return new FloatValue(state.GetValue());
                case FloatType.RandomMinMax: return new FloatMinMax(state.GetValue(), state.GetValue2());
                case FloatType.RandomMinMaxStep: return new FloatMinMaxStep(state.GetValue(), state.GetValue2(), state.GetAdditional());
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static IVector2 ToIVector2(this Vector2State state)
        {
            var value = state.GetValue();
            var value2 = state.GetValue2();
            switch (state.GetStateType())
            {
                case VectorType.Value: return new Vector2Value(value.x, value.y);
                case VectorType.RandomRect: return new Vector2Rect(value.x, value.y, value2.x, value2.y);
                case VectorType.RandomRectStep: return new Vector2RectStep(value.x, value.y, value2.x, value2.y, state.GetAdditional());
                case VectorType.RandomCircle: return new Vector2Circle(value.x, value.y, state.GetAdditional());
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static IVector2 ToIVector2(this AlignmentState state)
        {
            var value = state.GetValue();
            var value2 = state.GetValue2();
            switch (state.GetStateType())
            {
                case VectorType.Value: return new Vector2Value(value.x, value.y);
                case VectorType.RandomRect: return new Vector2Rect(value.x, value.y, value2.x, value2.y);
                case VectorType.RandomRectStep: return new Vector2RectStep(value.x, value.y, value2.x, value2.y, state.GetAdditional());
                case VectorType.RandomCircle: return new Vector2Circle(value.x, value.y, state.GetAdditional());
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static IVector3 ToIVector3(this Vector3State state)
        {
            var value = state.GetValue();
            var value2 = state.GetValue2();
            switch (state.GetStateType())
            {
                case VectorType.Value: return new Vector3Value(value.x, value.y, value.z);
                case VectorType.RandomRect: return new Vector3Rect(value.x, value.y, value.z, value2.x, value2.y, value2.z);
                case VectorType.RandomRectStep: return new Vector3RectStep(value.x, value.y, value.z, value2.x, value2.y, value2.z, state.GetAdditional());
                case VectorType.RandomCircle: return new Vector3Circle(value.x, value.y, value.z, state.GetAdditional());
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}