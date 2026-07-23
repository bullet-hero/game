using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enum.Values;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Core.Utils
{
    public static class CameraMath
    {
        public static float2 DefaultCameraSize => new(defaults.cameraZoom * GetRealAspect(), defaults.cameraZoom);
        public static RectTransform2D DefaultCameraTransform => new(defaults.position, defaults.layer, defaults.rotation,
            DefaultCameraSize, defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 GetCameraSize(this Camera camera)
        {
            var size = camera.orthographicSize * 2f; // orthographicSize is half from rect.size of camera
            return new float2(size * camera.aspect, size);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 GetCameraHalfSize(this Camera camera)
        {
            var size = camera.orthographicSize; // orthographicSize is half from rect.size of camera
            return new float2(size * camera.aspect, size);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 GetScreenRealSize() => new(Screen.width, Screen.height);

        private static readonly float2 BoundsMinMult = new(-1f, 1f);
        private static readonly float2 BoundsMaxMult = new(1f, -1f);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ScreenToLocal2D(this Camera camera, PanelSettings panelSettings, float2 worldScreenPosition)
        {
            var resolutionUI = panelSettings.GetResolutionUI();
            var cameraSize = camera.GetCameraHalfSize();
            var localCameraWorld = BHMath.Redistribute(worldScreenPosition, float2.zero,
                resolutionUI, cameraSize * BoundsMinMult, cameraSize * BoundsMaxMult);
            return localCameraWorld;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ScreenToWorld2D(this Camera camera, PanelSettings panelSettings, float2 worldScreenPosition)
        {
            var localCameraWorld = camera.ScreenToLocal2D(panelSettings, worldScreenPosition);
            var position = camera.transform.position;
            return new float2(position.x, position.y) + localCameraWorld;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rect CalculateCameraTargetRect(float targetAspect)
        {
            var realAspect = GetRealAspect();
            if (targetAspect > realAspect)
            {
                var height = realAspect / targetAspect;
                return new Rect(0f, (1f - height) * 0.5f, 1f, height);
            }

            var width = targetAspect / realAspect;
            return new Rect((1f - width) * 0.5f, 0f, width, 1f);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CalculateTargetRect(float realAspect, float targetAspect, float zoom)
        {
            if (targetAspect <= realAspect)
                return math.float2(targetAspect * zoom, zoom);
            
            // x * aspect / aspect * realAspect => x * realAspect, y => y * realAspect / aspect
            return math.float2(realAspect * zoom, realAspect / targetAspect * zoom);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CalculateRealFitHeight(float2 targetSize, float realAspect)
        {
            var targetAspect = targetSize.y / targetSize.x;
            if (targetAspect <= realAspect) return targetSize.y;
            
            return targetSize.x / realAspect;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetRealAspect() => Screen.width / (float)Screen.height;
        
        public static float GetGameAspect<TScreenLimitState>(this TScreenLimitState state)
            where TScreenLimitState : unmanaged, IScreenLimitState
        {
            switch (state.GetStateType())
            {
                case ScreenLimitType.None:
                {
                    return GetRealAspect();
                }
                case ScreenLimitType.Fixed:
                {
                    return state.GetValue1();
                }
                case ScreenLimitType.Bounds:
                {
                    var aspect = GetRealAspect();
                    aspect = math.clamp(aspect, state.GetValue1(), state.GetValue2());
                    return aspect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}