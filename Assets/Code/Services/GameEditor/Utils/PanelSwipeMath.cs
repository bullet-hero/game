using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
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

    // Two things this math deliberately keeps apart, because conflating them is what makes a
    // swipeable panel feel wrong:
    //
    // WHAT THE PANEL IS WORTH is a percentage of the SCREEN - the unit PanelLayoutMath already
    // takes and the unit the settings are authored in. WHAT THE FINGER DID is pixels. The frame's
    // own pixel size is therefore an argument on every conversion here rather than a field
    // somewhere: it changes with the window, and a drag that started before a resize must still
    // resolve against the frame it started in.
    //
    // WHERE THE PANEL IS and HOW OPEN IT LOOKS are also two questions, and the answer to the second
    // is normalized against MIN - neither against Max nor against the authored width. A panel has
    // two stable states, closed and open, so the arrow has two stable angles, 0 and 180, and every
    // angle between them belongs to the band between those states: the one stretch a drag may cross
    // and may not be left in. Normalizing against anything wider left the arrow parked half-turned
    // at every resting width below it - a panel sitting at Min looked like a panel mid-gesture, and
    // the readout said the panel was partly open when "partly open" is not a state it has.

    /// <summary>
    /// The decidable half of the panel swipe: a drag in pixels into a panel width in percent of the
    /// screen, the release decision, and the handle's rotation. Pure - it neither reads nor writes
    /// any element, which is what lets every rule here be a test.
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
        /// Clamps a dragged width into the panel's range. The whole of [0, Max] stays reachable
        /// WHILE the finger is down, Min included: the band under Min is invalid to rest in, not
        /// invalid to cross, and a drag that stuck at Min could never pull a panel shut. Which of
        /// the two edges it lands on is decided once, on release.
        /// </summary>
        public static float Clamp(float percent, PanelRange range)
            => math.clamp(percent, 0f, math.max(range.Max, 0f));

        /// <summary>
        /// What a released drag settles on. A panel has exactly two kinds of valid resting width -
        /// closed, or somewhere in [Min, Max] - and what lies between them is a band a drag may
        /// pass THROUGH but may not be left IN, so a release there goes to whichever edge is
        /// nearer. Ties open: half of a threshold is already a deliberate reach for it.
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
        /// What a click on the handle opens to: the width the last swipe left, or the authored
        /// default while no swipe has happened yet. Never below Min - a remembered width that no
        /// longer fits the range would open the panel into a state its own release forbids.
        /// </summary>
        public static float ResolveOpen(float rememberedPercent, PanelRange range)
        {
            var fallback = math.clamp(range.Default, range.Min, math.max(range.Max, range.Min));
            if (rememberedPercent <= 0f) return fallback;
            return math.clamp(rememberedPercent, range.Min, math.max(range.Max, range.Min));
        }

        /// <summary>
        /// The handle's angle: 0 closed, 180 at <see cref="PanelRange.Min"/> and at every width
        /// past it, sweeping between the two across the band where the panel is neither. So every
        /// width the panel can be LEFT at reads as fully turned, and a partial angle means a
        /// gesture is in progress - which is the whole of what the arrow reports.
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