using Unity.Mathematics;

namespace BH.Services.Shared.Utils
{
    /// <summary> Which side of the screen a docked panel is anchored to. </summary>
    public enum PanelEdge
    {
        Left = 0,
        Right = 1,
        Bottom = 2
    }

    /// <summary> A panel's drag limits, in percent of the whole screen. </summary>
    public readonly struct PanelRange
    {
        /// <summary>
        /// The narrowest width a panel may be LEFT at. Below it is not a width at all but the band
        /// between closed and open, which a release resolves to whichever of the two is nearer.
        /// </summary>
        public readonly float Min;

        /// <summary> What a click opens to before anything was ever dragged. </summary>
        public readonly float Default;

        /// <summary> The drag ceiling. Equal to <see cref="Default"/> means "no headroom". </summary>
        public readonly float Max;

        public PanelRange(float min, float @default, float max)
        {
            Min = min;
            Default = @default;
            Max = max;
        }
    }

    // Keeps apart WHAT THE PANEL IS WORTH (percent of the SCREEN; the frame's pixel size is an argument, so a
    // resize mid-drag cannot skew it) and WHAT THE FINGER DID (pixels). The arrow is normalized against MIN,
    // not Max or the authored width. Docs/Editor/PANELS.md

    /// <summary>
    /// The decidable half of the panel swipe: drag pixels to panel percent, the release decision, the handle
    /// rotation. Pure, so every rule here is a test.
    /// </summary>
    public static class PanelSwipeMath
    {
        /// <summary> Half a turn: the handle's arrow fully reversed. </summary>
        public const float OpenRotation = 180f;

        /// <summary> How long a click's open/close animation takes, in seconds. </summary>
        public const float AnimationDuration = 0.18f;

        /// <summary>
        /// A drag of <paramref name="dragPixels"/> along the panel's own axis, applied to the width
        /// the panel had when the drag started. Growth is rightward for a left panel and leftward /
        /// upward for the other two, which is the whole of what the edge decides here.
        /// </summary>
        public static float Resolve(float startPercent, float dragPixels, float framePixels, PanelEdge edge)
        {
            if (framePixels <= 0f) return startPercent;
            var deltaPercent = dragPixels * 100f / framePixels;
            return startPercent + (edge == PanelEdge.Left ? deltaPercent : -deltaPercent);
        }

        /// <summary>
        /// Clamps a dragged width into [0, Max]: Min stays crossable WHILE the finger is down (invalid to
        /// rest in, not to cross); the release picks the edge.
        /// </summary>
        public static float Clamp(float percent, PanelRange range)
            => math.clamp(percent, 0f, math.max(range.Max, 0f));

        /// <summary>
        /// What a released drag settles on: closed, or [Min, Max]. The band between is passed THROUGH, never
        /// left IN, so a release there goes to the nearer edge. Ties open.
        /// </summary>
        public static float Release(float percent, PanelRange range)
        {
            var min = math.max(range.Min, 0f);
            var max = math.max(range.Max, 0f);

            // A range whose Min exceeds its Max describes no open width at all, so the only answer
            // that is not itself forbidden by that range is closed.
            if (min > max) return 0f;

            if (percent >= min) return math.clamp(percent, min, max);
            return percent >= min * 0.5f ? min : 0f;
        }

        /// <summary>
        /// What a click opens to: the last swiped width, else the authored default; never below Min (the
        /// range's own release forbids that state).
        /// </summary>
        public static float ResolveOpen(float rememberedPercent, PanelRange range)
        {
            var fallback = math.clamp(range.Default, range.Min, math.max(range.Max, range.Min));
            if (rememberedPercent <= 0f) return fallback;
            return math.clamp(rememberedPercent, range.Min, math.max(range.Max, range.Min));
        }

        /// <summary>
        /// The handle's angle: 0 closed, 180 at <see cref="PanelRange.Min"/> and past it, sweeping across the
        /// band between; a partial angle means a gesture is in progress.
        /// </summary>
        public static float Rotation(float percent, float minPercent)
        {
            if (minPercent <= 0f) return percent > 0f ? OpenRotation : 0f;
            return OpenRotation * math.saturate(percent / minPercent);
        }

        /// <summary>
        /// One animation frame toward <paramref name="target"/>. Ease-out by fixed fraction per
        /// second, snapped once it is within a pixel's worth of the target so a lerp cannot leave
        /// the panel a hair off the width every other reader rounds to.
        /// </summary>
        public static float Step(float current, float target, float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return current;

            var distance = math.abs(target - current);
            if (distance <= SnapEpsilon) return target;

            // Exponential ease is framerate-independent by construction, which matters here because
            // this runs off an editor Tick that a heavy level does not keep at 60.
            var t = 1f - math.exp(-deltaSeconds / math.max(AnimationDuration, 1e-4f) * 4f);
            var next = math.lerp(current, target, math.saturate(t));
            return math.abs(target - next) <= SnapEpsilon ? target : next;
        }

        private const float SnapEpsilon = 0.05f;
    }
}