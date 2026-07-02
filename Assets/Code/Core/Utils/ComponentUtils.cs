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
        public static URPMaterialPropertyBaseColor CreateBaseColor(float4 value)
            => new() { Value = value };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseColor CreateBaseColor(float r, float g, float b, float a)
            => new() { Value = new float4(r, g, b, a) };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseColor CreateBaseColor(Color value)
            => new() { Value = value.ToFloat4() };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseColor CreateBaseColor(Vector4 value)
            => new() { Value = value.ToFloat4() };
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyGradientColorA CreateGradientColorA(float4 value)
            => new() { Value = value };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyGradientColorA CreateGradientColorA(float r, float g, float b, float a)
            => new() { Value = new float4(r, g, b, a) };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyGradientColorA CreateGradientColorA(Color value)
            => new() { Value = value.ToFloat4() };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyGradientColorA CreateGradientColorA(Vector4 value)
            => new() { Value = value.ToFloat4() };
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyGradientColorB CreateGradientColorB(float4 value)
            => new() { Value = value };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyGradientColorB CreateGradientColorB(float r, float g, float b, float a)
            => new() { Value = new float4(r, g, b, a) };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyGradientColorB CreateGradientColorB(Color value)
            => new() { Value = value.ToFloat4() };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyGradientColorB CreateGradientColorB(Vector4 value)
            => new() { Value = value.ToFloat4() };
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseMapST CreateBaseMapST(float4 value) => new() { Value = value };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseMapST CreateBaseMapST(float offsetX, float offsetY, float tillingX, float tillingY)
            => new() { Value = new float4(offsetX, offsetY, tillingX, tillingY) };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static URPMaterialPropertyBaseMapST CreateBaseMapST(Vector4 value) => new() { Value = value.ToFloat4() };
    }
}