using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enums.Values;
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
            var localCameraWorld = BHMath.Remap(worldScreenPosition, float2.zero,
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
        
        // ScreenToLocal2D above spans the WHOLE screen, and that is wrong for anything reading a
        // gameplay pointer: GameCameraService.Tick sets camera.rect to CalculateCameraTargetRect(...)
        // every frame, so the camera draws into a letterboxed sub-rect and everything outside it is
        // bar, not world. Mapping the full screen onto the camera's extents therefore skews by exactly
        // the bar size - invisible until now only because the editor camera is full-screen.
        //
        // The pair below takes the viewport into account. The overload taking an explicit Rect is the
        // testable one (no Camera state involved beyond its extents); the one without reads camera.rect,
        // which is what a driver calls. The original full-screen overloads stay, unchanged, for the
        // editor's own full-screen camera.

        /// <summary> Screen point (UI resolution space) to camera-local world offset, honouring the
        /// camera's viewport rect. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ScreenToLocalViewport2D(this Camera camera, PanelSettings panelSettings,
            float2 worldScreenPosition)
            => camera.ScreenToLocalViewport2D(panelSettings, worldScreenPosition, camera.rect);

        /// <summary> Screen point (UI resolution space) to camera-local world offset inside an explicit
        /// viewport rect, in Unity's bottom-up normalized viewport space. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ScreenToLocalViewport2D(this Camera camera, PanelSettings panelSettings,
            float2 worldScreenPosition, Rect viewport)
        {
            var resolutionUI = panelSettings.GetResolutionUI();
            var cameraSize = camera.GetCameraHalfSize();

            return ScreenToLocalViewport2D(worldScreenPosition, resolutionUI, cameraSize, viewport);
        }

        /// <summary> The pure core of the two above: no Camera, no PanelSettings, so the letterbox math
        /// itself is testable. </summary>
        public static float2 ScreenToLocalViewport2D(float2 worldScreenPosition, float2 resolutionUI,
            float2 cameraHalfSize, Rect viewport)
        {
            var normalized = new float2(
                math.abs(resolutionUI.x) > math.EPSILON ? worldScreenPosition.x / resolutionUI.x : 0f,
                math.abs(resolutionUI.y) > math.EPSILON ? worldScreenPosition.y / resolutionUI.y : 0f);

            // A screen position is measured from the top, a viewport rect from the bottom.
            var fromBottom = new float2(normalized.x, 1f - normalized.y);

            var width = math.abs(viewport.width) > math.EPSILON ? viewport.width : 1f;
            var height = math.abs(viewport.height) > math.EPSILON ? viewport.height : 1f;

            var inViewport = new float2(
                (fromBottom.x - viewport.x) / width,
                (fromBottom.y - viewport.y) / height);

            return math.lerp(-cameraHalfSize, cameraHalfSize, inViewport);
        }

        /// <summary> Screen point (UI resolution space) to world point, honouring the camera's viewport
        /// rect. This is what an in-world cursor is placed with. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ScreenToWorldViewport2D(this Camera camera, PanelSettings panelSettings,
            float2 worldScreenPosition)
            => camera.ScreenToWorldViewport2D(panelSettings, worldScreenPosition, camera.rect);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ScreenToWorldViewport2D(this Camera camera, PanelSettings panelSettings,
            float2 worldScreenPosition, Rect viewport)
        {
            var local = camera.ScreenToLocalViewport2D(panelSettings, worldScreenPosition, viewport);
            var position = camera.transform.position;
            return new float2(position.x, position.y) + local;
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

        // This replaced CalculateRealFitHeight, which was the same question answered with mismatched
        // units: it compared the target's HEIGHT/WIDTH ratio against a WIDTH/HEIGHT one, so anything
        // wider than the screen came back cropped - a 32x9 target on a 16:9 screen asked for 9 of
        // height where it needs 18. Its one caller was the editor's "frame the level camera" button,
        // and a level camera is screen-shaped whenever ScreenLimit is None, which is why the bug hid:
        // both branches agree exactly when the two aspects match. A Fixed/Bounds aspect does not
        // match, and neither does an arbitrary object, so nothing may approximate this any more.

        /// <summary> Camera height that fits <paramref name="targetSize"/> whole on a screen of
        /// <paramref name="realAspect"/> (width/height) - the larger of "as tall as it is" and "as
        /// tall as its own width forces". </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CalculateContainHeight(float2 targetSize, float realAspect)
        {
            if (realAspect <= math.EPSILON) return targetSize.y;
            return math.max(targetSize.y, targetSize.x / realAspect);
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