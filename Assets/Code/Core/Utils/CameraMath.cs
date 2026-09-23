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

        // ScreenToLocal2D above spans the WHOLE screen, and that is wrong for anything reading a
        // gameplay pointer: a level whose authored aspect differs from the device's occupies only a
        // letterboxed sub-rect and everything outside it is bar, not world, so mapping the full screen
        // onto the camera's extents skews by exactly the bar size - invisible until it was reported,
        // because the editor camera is full-screen.
        //
        // THAT SUB-RECT IS NO LONGER `camera.rect`. The camera is deliberately full-screen at a
        // constant pixel size - a viewport that moved every frame made URP reallocate its render
        // targets and cost 30 to 45 ms a frame on Android, see
        // `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md` - and the letterbox is applied when the frame is
        // composited. `BH.Shared.Rendering.LetterboxState` carries it, written by GameCameraService
        // from `CalculateCameraTargetRect` below, and that is what a caller must pass here.
        //
        // The pair below takes the viewport into account. The overload taking an explicit Rect is the
        // testable one (no Camera state involved beyond its extents); the one without reads
        // `camera.rect`, which is now always the whole screen - keep it for a genuinely full-screen
        // camera and pass the rect explicitly for anything reading a level. The original full-screen
        // overloads stay, unchanged, for the editor's own camera.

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

        // The pair below is the framing counterpart of ScreenToLocalViewport2D above, and it exists for
        // the mirror of that method's reason: the editor's camera IS full-screen, but the part of it an
        // author can see is only the hole the docked panels leave (the `input-panel` element), so
        // framing against the whole screen puts the framed thing behind the inspector as often as not.
        // Feeding camera.rect the same sub-rect instead was rejected: the level's own content, the
        // gizmo overlays and every pointer mapping already read a full-screen camera, and shrinking the
        // rect would black out everything the panels are drawn ON TOP of - the viewport is a hole in the
        // UI, not a letterbox.
        //
        // Two calls rather than one because the height is CLAMPED between them (CameraDragViewport
        // Settings.Min/MaxSize), and the off-centre offset has to be measured against the half-size that
        // survived that clamp, not against the one that was asked for.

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

        // THE REAL ASPECT ARRIVES AS AN ARGUMENT, and both halves of that are load-bearing.
        //
        // It is not read here because the only caller is FrameMath.GetScreenLimit, which runs inside
        // BuildCameraJob on a WORKER THREAD - Screen is main-thread-only, and under BH_USE_BURST a
        // managed static call is not compilable at all, so a release build silently loses Burst on
        // that job. The sample is taken where the job is SCHEDULED instead, which is provably the
        // main thread (Unity refuses to schedule from anywhere else).
        //
        // And it is ONE sample rather than two, which is the correctness half: whatever this resolves
        // to is divided by the real aspect again in CalculateCameraTargetRect, on the main thread, one
        // step later. Two independent reads of Screen can disagree across a resize, and a
        // ScreenLimitType.None frame then letterboxes itself - a level that asked for no bars gets the
        // picture boxed into the middle of the window.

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