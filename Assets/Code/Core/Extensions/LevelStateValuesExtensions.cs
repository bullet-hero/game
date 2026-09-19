using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BH.Core.Models.States;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Extensions
{
    // Converts between the SDK's authored values and the runtime's flat structs, and nothing else.
    // A parallel family of resolvers used to live here (GetFloat/GetVector2/... off UnityEngine
    // .Random, one roll at load time) - they were unreachable from anything but a scratch script,
    // and keeping a second, unseeded way to turn a tagged value into a number around is how a
    // playback path quietly stops being replayable. The one resolver is
    // StateValuesExtensions.Get*(in RandomKey).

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
        public static float2 MinToFloat2(this Vector2RectUniform value) => new(value.MinX, value.MinY);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MaxToFloat2(this Vector2RectUniform value) => new(value.MaxX, value.MaxY);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MinToFloat2(this Vector2RectStepUniform value) => new(value.MinX, value.MinY);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MaxToFloat2(this Vector2RectStepUniform value) => new(value.MaxX, value.MaxY);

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
        public static float3 MinToFloat3(this Vector3RectUniform value) => new(value.MinX, value.MinY, value.MinZ);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MaxToFloat3(this Vector3RectUniform value) => new(value.MaxX, value.MaxY, value.MaxZ);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MinToFloat3(this Vector3RectStepUniform value) => new(value.MinX, value.MinY, value.MinZ);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MaxToFloat3(this Vector3RectStepUniform value) => new(value.MaxX, value.MaxY, value.MaxZ);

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
        public static float4 MinToFloat4(this Vector4RectUniform value) => new(value.MinX, value.MinY, value.MinZ, value.MinW);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MaxToFloat4(this Vector4RectUniform value) => new(value.MaxX, value.MaxY, value.MaxZ, value.MaxW);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MinToFloat4(this Vector4RectStepUniform value) => new(value.MinX, value.MinY, value.MinZ, value.MinW);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MaxToFloat4(this Vector4RectStepUniform value) => new(value.MaxX, value.MaxY, value.MaxZ, value.MaxW);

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

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MinToFloat4(this Color4MinMaxUniform value) => new(value.MinR, value.MinG, value.MinB, value.MinA);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MaxToFloat4(this Color4MinMaxUniform value) => new(value.MaxR, value.MaxG, value.MaxB, value.MaxA);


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
        public static float3 MinToFloat3(this Color3MinMaxUniform value) => new(value.MinR, value.MinG, value.MinB);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MaxToFloat3(this Color3MinMaxUniform value) => new(value.MaxR, value.MaxG, value.MaxB);

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 IntensityToFloat2(this ShakeKey value) => new(value.IntensityX * value.Intensity, value.IntensityY * value.Intensity);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this UVKey value) => new(value.Tiling.X, value.Tiling.Y, value.Offset.X, value.Offset.Y);

        // Deliberately a pure function taking the language rather than reading a global: it is the
        // whole of what "resolving a localized string" means in this project, and keeping it free of
        // state is what lets every branch of the fallback chain be tested without a running game.
        // Callers with DI use Core.Services.LocalizationService.Resolve, which is this plus the
        // currently active language.
        //
        // The chain never gives up on showing SOMETHING. A level authored in one language and read
        // in another is the normal case, not an error, and a blank line tells the player nothing
        // about why.

        /// <summary> Resolves a possibly-localized string for one language: exact code, then the
        /// language without its region, then the default language, then whatever was authored first,
        /// then empty. </summary>
        public static string ToStringItem(this IString value, string languageCode)
        {
            switch (value.GetModelType())
            {
                case StringType.Value:
                {
                    var valueValue = (StringValue)value;
                    return valueValue.Value ?? string.Empty;
                }
                case StringType.Localized:
                {
                    var strings = ((StringLocalized)value).Strings;
                    if (strings == null || strings.Count == 0) return string.Empty;

                    if (TryMatch(strings, languageCode, out var exact)) return exact;

                    // "pt-BR" asked for, only "pt" authored: a regional variant of the right language
                    // beats an unrelated one, and an author writing one Portuguese means it for both.
                    var separator = languageCode?.IndexOf('-') ?? -1;
                    if (separator > 0 && TryMatch(strings, languageCode[..separator], out var language))
                        return language;

                    if (TryMatch(strings, ValueRules.DefaultLanguageCode, out var fallback)) return fallback;

                    return strings[0].Value ?? string.Empty;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        private static bool TryMatch(List<StringLanguage> strings, string languageCode, out string result)
        {
            result = null;
            if (string.IsNullOrEmpty(languageCode)) return false;

            foreach (var entry in strings)
            {
                if (entry == null) continue;
                if (!string.Equals(entry.LanguageCode, languageCode, StringComparison.OrdinalIgnoreCase)) continue;

                result = entry.Value ?? string.Empty;
                return true;
            }
            return false;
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
                case VectorType.RandomRectUniform: return new Vector2RectUniform(value.x, value.y, value2.x, value2.y);
                case VectorType.RandomRectStepUniform: return new Vector2RectStepUniform(value.x, value.y, value2.x, value2.y, state.GetAdditional());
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
                case VectorType.RandomRectUniform: return new Vector2RectUniform(value.x, value.y, value2.x, value2.y);
                case VectorType.RandomRectStepUniform: return new Vector2RectStepUniform(value.x, value.y, value2.x, value2.y, state.GetAdditional());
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
                case VectorType.RandomRectUniform: return new Vector3RectUniform(value.x, value.y, value.z, value2.x, value2.y, value2.z);
                case VectorType.RandomRectStepUniform: return new Vector3RectStepUniform(value.x, value.y, value.z, value2.x, value2.y, value2.z, state.GetAdditional());
                case VectorType.RandomCircle: return new Vector3Circle(value.x, value.y, value.z, state.GetAdditional());
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}