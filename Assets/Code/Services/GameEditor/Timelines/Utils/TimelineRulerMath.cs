using BH.SDK.Models.Enums.Settings;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Shared math for the frame ruler: FrameTextDrawer (labels) and FrameLinesDrawer (lines)
    /// compute step and range with the SAME code, so lines match labels at any zoom. </summary>
    public static class TimelineRulerMath
    {
        /// <summary> Visible frame range snapped to the step grid in REAL frame space, anchored to the
        /// timeline's own first frame regardless of zoom/scroll. Snapping happens before callers add
        /// BaseTimelineView.ContentOffsetFrames back, or the grid would land on nice LOCAL numbers. False on
        /// degenerate scale. </summary>
        public static bool TryGetVisibleRange(in TimelineDrawContext context, float pixelsPerFrame,
            float minSpacingPx, float overscanPx, int startPadFrames,
            out int firstFrame, out int lastFrame, out int step, out float frameWidth)
        {
            firstFrame = 0;
            lastFrame = -1;
            step = 1;

            frameWidth = pixelsPerFrame * context.Scale;
            if (frameWidth < 1e-3f) return false;

            // adaptive step: minimum number of frames between marks -> nearest "nice" step
            step = SelectStep(minSpacingPx / frameWidth);

            if (!TryGetRawRange(in context, frameWidth, overscanPx, startPadFrames,
                    out firstFrame, out lastFrame))
                return false;

            firstFrame = SnapDown(firstFrame, step);
            return lastFrame >= firstFrame;
        }

        // Major and minor are ONE calculation: a time ladder has no "a label always has a line" property
        // (labels every 15 over lines every 10), so the line step is DERIVED from the label step by dividing
        // it (Docs/Editor/TIMELINES.md).

        /// <summary>
        /// The whole ruler for one redraw: the visible range, the label step and the line step that
        /// divides it. <paramref name="framerate"/> is the level's, and is what every time format is
        /// resolved against. Returns false on degenerate scale (nothing to draw).
        /// </summary>
        public static bool TryGetRuler(in TimelineDrawContext context, float pixelsPerFrame,
            float minLabelSpacingPx, float minLineSpacingPx, float overscanPx, int startPadFrames,
            TimelineTimeFormat format, int framerate, out TimelineRuler ruler)
        {
            ruler = default;

            var frameWidth = pixelsPerFrame * context.Scale;
            if (frameWidth < 1e-3f) return false;

            if (!TryGetRawRange(in context, frameWidth, overscanPx, startPadFrames,
                    out var first, out var last))
                return false;

            var major = SelectMajorStep(minLabelSpacingPx / frameWidth, format, framerate);
            var minor = SelectMinorStep(major, minLineSpacingPx / frameWidth);

            ruler = new TimelineRuler(first, last, frameWidth, major, minor, AnchorOf(format));
            return true;
        }

        /// <summary> The label step one format wants at this zoom, in frames. </summary>
        public static int SelectMajorStep(float minFrames, TimelineTimeFormat format, int framerate)
        {
            // BarsBeats resolves against the tempo map and cannot answer here (see
            // TimelineBarRulerMath); what it returns is the fallback a level with no beats takes.
            return format == TimelineTimeFormat.Frames
                ? SelectStep(minFrames)
                : SelectTimeStep(minFrames, framerate);
        }

        // A divisor of the framerate keeps sub-second labels round (step 3 at 60 fps: :00 :03 ... :57, back
        // to :00); a step of 7 would drift across the second boundary.

        /// <summary> The label step for a time format: a divisor of the framerate below a second, a "nice"
        /// number of whole seconds from one up; a framerate with no usable divisor (a prime) falls back to
        /// the plain ladder. </summary>
        public static int SelectTimeStep(float minFrames, int framerate)
        {
            if (framerate < 1) framerate = 1;
            if (minFrames <= 1f) return 1;

            if (minFrames < framerate)
            {
                var divisor = SelectFramerateDivisor(minFrames, framerate);
                if (divisor > 0) return divisor;

                // No divisor fits: a composite framerate has none left below a second (60 stops at 30), so a
                // whole second is next; a prime has no rungs at all, so the plain ladder is the answer.
                return HasProperDivisor(framerate)
                    ? framerate
                    : math.min(SelectStep(minFrames), framerate);
            }

            var seconds = minFrames / framerate;
            for (var i = 0; i < SecondSteps.Length; i++)
            {
                if (SecondSteps[i] >= seconds)
                    return SecondSteps[i] * framerate;
            }

            // Past an hour the ladder simply doubles; a level cannot reach far past this anyway
            // (FrameRules.MaxFrameDuration is 4.6 hours at 60 fps).
            var step = SecondSteps[SecondSteps.Length - 1] * framerate;
            while (step < minFrames && step < int.MaxValue / 2)
                step *= 2;
            return step;
        }

        /// <summary>
        /// The line step: the finest DIVISOR of <paramref name="major"/> that still keeps lines
        /// <paramref name="minFrames"/> apart, so every label provably sits on a line. Falls back to
        /// the label step itself, never below it.
        /// </summary>
        public static int SelectMinorStep(int major, float minFrames)
        {
            if (major < 1) return 1;
            if (minFrames < 1f) minFrames = 1f;

            for (var i = 0; i < MinorDivisors.Length; i++)
            {
                var divisor = MinorDivisors[i];
                if (major % divisor != 0) continue;

                var minor = major / divisor; // exact - the remainder was just checked
                if (minor >= minFrames) return minor;
            }

            return major;
        }

        /// <summary> "Nice" steps: 1, 2, 5, 10, 20, 50, 100, 200, 500 ... </summary>
        public static int SelectStep(float minFrames)
        {
            var pow = 1;
            while (pow < int.MaxValue / 10)
            {
                if (pow >= minFrames) return pow;
                if (pow * 2 >= minFrames) return pow * 2;
                if (pow * 5 >= minFrames) return pow * 5;
                pow *= 10;
            }

            return pow;
        }

        // Anchored on the timeline's first frame, not zero: a whole-second step at 60 fps then lands on
        // frames 1, 61, 121 (exactly 0:00, 0:01, 0:02), where zero would land on 0, 60, 120 (frame 60 begins
        // at 59/60 s).

        /// <summary> Floor-snaps a frame onto the step grid, anchored on the timeline's first frame. </summary>
        public static int SnapDown(int frame, int step) => SnapDown(frame, step, FrameRules.MinFrame);

        // A ruler anchors where its own counting starts. Time labels name the instant a frame BEGINS, so
        // they anchor on MinFrame; frame labels want the round numbers an author says aloud (50, 100, 150),
        // so they anchor on zero, which is not a frame (see MarkFrame).

        /// <summary> <paramref name="frame"/> snapped down onto a grid of <paramref name="step"/>
        /// anchored on <paramref name="anchor"/> - see <see cref="AnchorOf"/>. </summary>
        public static int SnapDown(int frame, int step, int anchor)
        {
            if (step < 1) return frame;

            // A plain `%` is not enough here since the offset can be negative (inside the pad) and
            // C#'s `%` keeps the dividend's sign, which would snap AWAY from the anchor.
            var elapsed = frame - anchor;
            var mod = elapsed % step;
            if (mod < 0) mod += step;
            return frame - mod;
        }

        /// <summary> Which frame a format's grid is anchored on: zero for frame numbers, the
        /// timeline's first frame for anything counting time. </summary>
        public static int AnchorOf(TimelineTimeFormat format) =>
            format == TimelineTimeFormat.Frames ? FrameRules.NoFrame : FrameRules.MinFrame;

        /// <summary> The frame a grid mark is drawn on: zero and anything the start pad puts before it
        /// collapse onto the first frame (a frame ruler reads 1, 50, 100). Callers must drop the duplicates;
        /// both drawers collect into a set. </summary>
        public static int MarkFrame(int frame) =>
            frame < FrameRules.MinFrame ? FrameRules.MinFrame : frame;

        /// <summary> Whole-second steps a ruler is allowed to take, in the order they read best. </summary>
        private static readonly int[] SecondSteps = { 1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600 };

        /// <summary> Largest first: the finest subdivision that fits is the one taken. </summary>
        private static readonly int[] MinorDivisors = { 10, 6, 5, 4, 3, 2 };

        // The divisor table is rebuilt only when the framerate changes, which in practice is once
        // per level: every timeline redraw of every one of the four timelines asks for it.
        private static int _divisorFramerate;
        private static int[] _divisors;

        /// <summary>
        /// Smallest divisor of <paramref name="framerate"/> that is at least
        /// <paramref name="minFrames"/> and still below a whole second, or 0 when there is none.
        /// </summary>
        public static int SelectFramerateDivisor(float minFrames, int framerate)
        {
            var divisors = GetDivisors(framerate);
            for (var i = 0; i < divisors.Length; i++)
            {
                if (divisors[i] >= minFrames) return divisors[i];
            }

            return 0;
        }

        /// <summary> Whether the framerate has any divisor between 1 and itself. </summary>
        public static bool HasProperDivisor(int framerate) => GetDivisors(framerate).Length > 1;

        /// <summary> Proper divisors of the framerate, ascending, excluding the framerate itself. </summary>
        private static int[] GetDivisors(int framerate)
        {
            if (_divisors != null && _divisorFramerate == framerate) return _divisors;

            var count = 0;
            for (var i = 1; i < framerate; i++)
                if (framerate % i == 0)
                    count++;

            var result = new int[count];
            var index = 0;
            for (var i = 1; i < framerate; i++)
                if (framerate % i == 0)
                    result[index++] = i;

            _divisorFramerate = framerate;
            _divisors = result;
            return result;
        }

        /// <summary> The unsnapped visible range in REAL frame space, clamped to the content. </summary>
        private static bool TryGetRawRange(in TimelineDrawContext context, float frameWidth,
            float overscanPx, int startPadFrames, out int firstFrame, out int lastFrame)
        {
            firstFrame = (int)math.floor((context.ViewportPosition.x - overscanPx) / frameWidth) - startPadFrames;
            lastFrame = (int)math.ceil((context.ViewportMax.x + overscanPx) / frameWidth) - startPadFrames;

            firstFrame = math.max(firstFrame, -startPadFrames); // never draw further left than the padded region allows
            lastFrame = math.min(lastFrame, context.LastFrame);

            return lastFrame >= firstFrame;
        }
    }

    /// <summary> One redraw's ruler: the visible range plus two steps, the finer dividing the coarser. <see
    /// cref="RawFirstFrame"/> is unsnapped: each caller snaps it to its OWN step, keeping a label and its
    /// line on one frame. </summary>
    public readonly struct TimelineRuler
    {
        public readonly int RawFirstFrame;
        public readonly int LastFrame;
        public readonly float FrameWidth;

        /// <summary> Frames between two labels. </summary>
        public readonly int MajorStep;

        /// <summary> Frames between two grid lines; divides <see cref="MajorStep"/>. </summary>
        public readonly int MinorStep;

        /// <summary> Which frame both grids are anchored on - see <see cref="TimelineRulerMath.AnchorOf"/>. </summary>
        public readonly int Anchor;

        public TimelineRuler(int rawFirstFrame, int lastFrame, float frameWidth, int majorStep,
            int minorStep, int anchor)
        {
            RawFirstFrame = rawFirstFrame;
            LastFrame = lastFrame;
            FrameWidth = frameWidth;
            MajorStep = majorStep;
            MinorStep = minorStep;
            Anchor = anchor;
        }

        /// <summary> First frame of the visible range snapped onto the given step's grid. </summary>
        public int FirstFrame(int step) => TimelineRulerMath.SnapDown(RawFirstFrame, step, Anchor);
    }
}