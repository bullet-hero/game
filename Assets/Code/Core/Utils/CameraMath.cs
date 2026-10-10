using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK;
using BH.SDK.Models.Enums.Values;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Core.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class CameraMath
    {
        public static float2 DefaultCameraSize => new(defaults.cameraZoom * GetRealAspect(), defaults.cameraZoom);

        public static RectTransform2D DefaultCameraTransform => new(defaults.position, defaults.layer,
            defaults.rotation,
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
        public static float2 ScreenToLocal2D(this Camera camera, PanelSettings panelSettings,
            float2 worldScreenPosition)
        {
            var resolutionUI = panelSettings.GetResolutionUI();
            var cameraSize = camera.GetCameraHalfSize();
            var localCameraWorld = BHMath.Remap(worldScreenPosition, float2.zero,
                resolutionUI, cameraSize * BoundsMinMult, cameraSize * BoundsMaxMult);
            return localCameraWorld;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ScreenToWorld2D(this Camera camera, PanelSettings panelSettings,
            float2 worldScreenPosition)
        {
            var localCameraWorld = camera.ScreenToLocal2D(panelSettings, worldScreenPosition);
            var position = camera.transform.position;
            return new float2(position.x, position.y) + localCameraWorld;
        }

        // The full-screen overloads skew a gameplay pointer by the letterbox bar size. The camera is always
        // full-screen, so pass LetterboxState's rect (from CalculateCameraTargetRect) to the Rect overload.
        // Why camera.rect is not the letterbox: Docs/Issues/CAMERA_LETTERBOX_HISTORY.md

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

        // Both sides compare the same ratio: a target wider than the screen must ask for MORE height.
        // Screen-shaped levels (ScreenLimit None) agree by accident; Fixed/Bounds and objects do not.

        /// <summary> Camera height that fits <paramref name="targetSize"/> whole on a screen of
        /// <paramref name="realAspect"/> (width/height) - the larger of "as tall as it is" and "as
        /// tall as its own width forces". </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CalculateContainHeight(float2 targetSize, float realAspect)
        {
            if (realAspect <= math.EPSILON) return targetSize.y;
            return math.max(targetSize.y, targetSize.x / realAspect);
        }

        // Framing twin of ScreenToLocalViewport2D: frames into the docked-panel hole (input-panel)
        // camera.rect stays full-screen - the viewport is a hole in the UI, not a letterbox.
        // Two calls: the height is clamped between them; the offset uses the half-size that survived.

        /// <summary> Full-screen camera height that fits <paramref name="targetSize"/> whole inside
        /// <paramref name="viewport"/> - a sub-rect of the screen in Unity's bottom-up normalized
        /// viewport space. A degenerate rect falls back to the whole screen. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CalculateContainHeightViewport(float2 targetSize, float realAspect, Rect viewport)
        {
            var width = math.abs(viewport.width);
            var height = math.abs(viewport.height);
            if (width <= math.EPSILON || height <= math.EPSILON) return CalculateContainHeight(targetSize, realAspect);

            return CalculateContainHeight(targetSize, realAspect * width / height) / height;
        }

        /// <summary> Camera position that puts <paramref name="targetCenter"/> at the centre of
        /// <paramref name="viewport"/> instead of at the centre of the screen. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CalculateViewportCenterPosition(float2 targetCenter, float2 cameraHalfSize, Rect viewport)
        {
            var center = new float2(viewport.center.x, viewport.center.y);
            return targetCenter - math.lerp(-cameraHalfSize, cameraHalfSize, center);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetRealAspect() => Screen.width / (float)Screen.height;

        // The real aspect is an ARGUMENT: the caller runs in BuildCameraJob on a worker thread, where Screen
        // is main-thread-only and a managed static call loses Burst. ONE sample shared with
        // CalculateCameraTargetRect - two reads can disagree across a resize and box a None frame.

        /// <summary> The aspect this screen-limit state asks the camera to frame,
        /// <paramref name="realAspect"/> being the screen's own for the states that defer to it. </summary>
        public static float GetGameAspect<TScreenLimitState>(this TScreenLimitState state, float realAspect)
            where TScreenLimitState : unmanaged, IScreenLimitState
        {
            switch (state.GetStateType())
            {
                case ScreenLimitType.None:
                {
                    return realAspect;
                }
                case ScreenLimitType.Fixed:
                {
                    return state.GetValue1();
                }
                case ScreenLimitType.Bounds:
                {
                    return math.clamp(realAspect, state.GetValue1(), state.GetValue2());
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}