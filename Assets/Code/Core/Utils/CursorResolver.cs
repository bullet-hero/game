using System.Runtime.CompilerServices;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Core.Utils
{
    // Turns one frame of device input into a world-space cursor target. Pure math with no engine state,
    // which is what lets the whole matrix be tested without a device attached: a driver's job ends at
    // producing a normalized sample, and everything from there is this file.
    //
    // Two spaces meet here, and mixing them up is the mistake to avoid. A sample is NORMALIZED to the
    // camera rect - [-1, 1] per axis for a position, the same units per axis for a delta - so a mouse,
    // a stick and a tilt all arrive comparable and a level plays the same on any screen. A target is in
    // WORLD units, rotated and scaled by the camera's own transform. Nothing in between is stored in
    // pixels.
    //
    // Clamping the result into the camera is NOT done here, deliberately: the project already has one
    // implementation of "keep this circle inside that rect" (GamePlayer's CollisionUtils.ClampCircleInRect,
    // what the avatar itself uses), Core sits below GamePlayer and cannot call it, and a second copy of
    // that math would be a second thing to keep correct. The caller in Services.Shared applies it to
    // whatever this returns - see ControlService.

    /// <summary>
    /// Cursor math: dead zone, inversion, smoothing, and the two ways a cursor target is produced -
    /// remapped from an absolute position, or accumulated from a delta.
    /// </summary>
    public static class CursorResolver
    {
        /// <summary> Radial dead zone with rescaling: input just past the threshold resolves to nearly
        /// zero rather than jumping to the threshold's own magnitude. </summary>
        public static float2 ApplyDeadZone(float2 value, float deadZone)
        {
            if (deadZone <= 0f) return value;

            var length = math.length(value);
            if (length <= deadZone) return float2.zero;
            if (length <= math.EPSILON) return float2.zero;

            var rescaled = math.min((length - deadZone) / (1f - deadZone), 1f);
            return value / length * rescaled;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ApplyInvert(float2 value, bool invertX, bool invertY)
            => new(invertX ? -value.x : value.x, invertY ? -value.y : value.y);

        // Frame-rate independent: the same smoothing setting has to feel the same at 60 and at 240 fps,
        // so the lerp factor is an exponential decay over deltaTime rather than a raw per-frame constant.

        /// <summary> Blends towards a new value. 0 disables smoothing entirely. </summary>
        public static float2 Smooth(float2 previous, float2 current, float smoothing, float deltaTime)
        {
            if (smoothing <= 0f) return current;

            var factor = 1f - math.exp(-deltaTime / math.max(smoothing, math.EPSILON));
            return math.lerp(previous, current, math.saturate(factor));
        }

        /// <summary> Absolute mode: a normalized position inside the camera rect becomes a world
        /// point. (0, 0) is the camera's centre, (±1, ±1) its corners. </summary>
        public static float2 ResolveAbsolute(float2 normalized, in RectTransform2D cameraRect)
            => NormalizedToWorld(normalized, cameraRect);

        /// <summary> Relative mode: a normalized delta moves the previous world target. Sensitivity
        /// multiplies the delta, never the resulting position - scaling the position instead would drag
        /// the cursor towards or away from the camera centre on every frame. </summary>
        public static float2 ResolveRelative(float2 previousTarget, float2 delta, float sensitivity,
            in RectTransform2D cameraRect)
        {
            var scaled = delta * sensitivity;
            return previousTarget + NormalizedToWorldOffset(scaled, cameraRect);
        }

        /// <summary> Keeps a target at the same place ON SCREEN while the camera under it moves, turns or
        /// zooms: the point it held inside the previous camera rect, read back inside the current one.
        /// This is what an absolute cursor gets for free by resolving against the view every frame, and
        /// what a relative one has to be given before its delta is added. </summary>
        public static float2 CarryWithCamera(float2 target, in RectTransform2D previousCameraRect,
            in RectTransform2D cameraRect)
            => NormalizedToWorld(WorldToNormalized(target, previousCameraRect), cameraRect);

        /// <summary> Where a cursor is born: on the avatar when the player asked for that, otherwise
        /// wherever it was left. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ResolveOrigin(float2 lastTarget, float2 avatarPosition, bool recenter)
            => recenter ? avatarPosition : lastTarget;

        /// <summary> World point for a normalized position inside the camera rect. </summary>
        public static float2 NormalizedToWorld(float2 normalized, in RectTransform2D cameraRect)
            => cameraRect.GetCenterPoint() + NormalizedToWorldOffset(normalized, cameraRect);

        /// <summary> World-space offset for a normalized offset - the same mapping as
        /// <see cref="NormalizedToWorld"/> without the camera's own position. </summary>
        public static float2 NormalizedToWorldOffset(float2 normalized, in RectTransform2D cameraRect)
        {
            var half = cameraRect.HalfFullSize;
            return (normalized * half).RotateVector(cameraRect.rotation);
        }

        /// <summary> The inverse: a world point as a normalized position inside the camera rect. Used
        /// when a relative cursor has to start from where an absolute one left off. </summary>
        public static float2 WorldToNormalized(float2 world, in RectTransform2D cameraRect)
        {
            var offset = (world - cameraRect.GetCenterPoint()).RotateVector(-cameraRect.rotation);
            var half = cameraRect.HalfFullSize;

            return new float2(
                math.abs(half.x) > math.EPSILON ? offset.x / half.x : 0f,
                math.abs(half.y) > math.EPSILON ? offset.y / half.y : 0f);
        }
    }
}