using System.Runtime.CompilerServices;
using BH.Core.Models.Components;
using BH.Shared.Extensions;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;

namespace BH.Core.Utils
{
    public static class ComponentUtils
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TextureInstanceIndexComponent CreateTextureIndex(int index) => new() { Value = index };
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseColor CreateBaseColor(float4 value) => new() { Value = value };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseColor CreateBaseColor(float r, float g, float b, float a) => new() { Value = new float4(r, g, b, a) };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseColor CreateBaseColor(Color value) => new() { Value = value.ToFloat4() };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseColor CreateBaseColor(Vector4 value) => new() { Value = value.ToFloat4() };
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorBL CreateColorBL(float4 value) => new() { Value = value };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorBL CreateColorBL(float r, float g, float b, float a) => new() { Value = new float4(r, g, b, a) };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorBL CreateColorBL(Color value) => new() { Value = value.ToFloat4() };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorBL CreateColorBL(Vector4 value) => new() { Value = value.ToFloat4() };
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorBR CreateColorBR(float4 value) => new() { Value = value };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorBR CreateColorBR(float r, float g, float b, float a) => new() { Value = new float4(r, g, b, a) };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorBR CreateColorBR(Color value) => new() { Value = value.ToFloat4() };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorBR CreateColorBR(Vector4 value) => new() { Value = value.ToFloat4() };
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorTL CreateColorTL(float4 value) => new() { Value = value };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorTL CreateColorTL(float r, float g, float b, float a) => new() { Value = new float4(r, g, b, a) };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorTL CreateColorTL(Color value) => new() { Value = value.ToFloat4() };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorTL CreateColorTL(Vector4 value) => new() { Value = value.ToFloat4() };
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorTR CreateColorTR(float4 value) => new() { Value = value };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorTR CreateColorTR(float r, float g, float b, float a) => new() { Value = new float4(r, g, b, a) };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorTR CreateColorTR(Color value) => new() { Value = value.ToFloat4() };
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyColorTR CreateColorTR(Vector4 value) => new() { Value = value.ToFloat4() };
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseMapUV CreateBaseMapUV(float4 value) => new() { Value = value };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseMapUV CreateBaseMapUV(float offsetX, float offsetY, float tillingX, float tillingY)
            => new() { Value = new float4(offsetX, offsetY, tillingX, tillingY) };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseMapUV CreateBaseMapUV(Vector4 value) => new() { Value = value.ToFloat4() };
    }
}