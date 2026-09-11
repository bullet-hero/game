using BH.SDK.Models.Enums.Settings;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Shared math for the frame ruler. Extracted separately so that FrameTextDrawer (labels)
    /// and FrameLinesDrawer (grid lines) calculate step and range with the SAME code —
    /// then lines are guaranteed to match labels at any zoom, rather than "almost match"
    /// due to two independent implementations.
    /// </summary>
    public static class TimelineRulerMath
    {
        /// <summary>
        /// Visible frame range snapped to the step grid, in REAL frame space - always anchored to the
        /// timeline's own first frame regardless of zoom/scroll, even though the underlying
        /// content-local pixel space is shifted by BaseTimelineView.ContentOffsetFrames. Snapping
        /// happens here, in real-frame terms, BEFORE any caller adds that offset back for rendering
        /// position - snapping in content-local space instead would make the grid and the labels
        /// land on "nice" LOCAL numbers but odd real ones. The range below the first frame is
        /// intentionally reachable - that is the padding's whole purpose - but it exists purely as
        /// this internal rendering trick.
        /// Returns false on degenerate scale (nothing to draw).
        /// </summary>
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

        // MAJOR AND MINOR ARE ONE CALCULATION NOW, and that is what the time formats forced. While
        // both drawers picked a step out of the same 1/2/5x10^k ladder anchored to frame 0, two
        // independent calls could not disagree about WHERE a mark goes - a label at 10 always had a
        // line under it whether the lines were stepping by 1, 2 or 5. A time ladder has no such
        // property (labels every 15 frames over lines every 10 puts a label on frame 15 with no line
        // anywhere near it), so the line step is now DERIVED from the label step by dividing it, and
        // "every label sits on a line" is true by construction rather than by the ladder's shape.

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

        // A DIVISOR OF THE FRAMERATE IS WHAT MAKES A SUB-SECOND LABEL READABLE, and it is the whole
        // reason this is not the 1/2/5 ladder measured in seconds. A step of 3 frames at 60 fps puts
        // labels on :00 :03 :06 ... :57 and back to :00 - every one of them a round twentieth of a
        // second, and the column returns to zero on the second. A step of 7 would run :00 :07 ...
        // :56 :03, drifting across the second boundary and spelling a different set of numbers in
        // every second of the level.

        /// <summary>
        /// The label step for a time format: below a second, a divisor of the framerate; at or above
        /// one, a "nice" number of whole seconds. A framerate with no usable divisor (a prime, say)
        /// falls back to the plain ladder rather than jumping straight to a whole second.
        /// </summary>
        public static int SelectTimeStep(float minFrames, int framerate)
        {
            if (framerate < 1) framerate = 1;
            if (minFrames <= 1f) return 1;

            if (minFrames < framerate)
            {
                var divisor = SelectFramerateDivisor(minFrames, framerate);
                if (divisor > 0) return divisor;

                // No divisor fits, and WHY decides what to do instead. A composite framerate simply
                // has none left below a second (60 fps stops at 30), so a whole second is the next
                // rung and taking the ladder here would spell 50-frame labels that drift across the
                // second. A framerate with no proper divisor at all (a prime) has no rungs to offer
                // in the first place, and jumping it straight to a whole second would leave a level
                // at 61 fps with no sub-second grid whatsoever - there the ladder is the answer.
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

        // ANCHORED ON THE TIMELINE'S FIRST FRAME, not on zero, and the difference is visible: with
        // a whole-second step at 60 fps, anchoring on zero puts labels on frames 0, 60, 120 - whose
        // timecodes are a fraction of a second off, since frame 60 begins at 59/60 s. Anchored on
        // FrameRules.MinFrame they land on 1, 61, 121, i.e. exactly 0:00, 0:01, 0:02.

        /// <summary> Floor-snaps a frame onto the step grid, anchored on the timeline's first frame. </summary>
        public static int SnapDown(int frame, int step) => SnapDown(frame, step, FrameRules.MinFrame);

        // A RULER ANCHORS WHERE ITS OWN COUNTING STARTS, and the two formats genuinely disagree
        // about that - which is why the anchor is an argument rather than a constant.
        //
        // A time label names the instant a frame BEGINS, and frame FrameRules.MinFrame begins at
        // t = 0, so a second-stepping ruler anchored there spells 0:00, 0:01, 0:02 on frames 1, 61,
        // 121. A frame label names the frame itself, and an author reading a frame ruler wants the
        // round numbers they would say out loud - 50, 100, 150, not 51, 101, 151. Anchoring THAT on
        // the first frame is what the origin move accidentally did, and it made the ruler useless
        // for the counting the whole change was made for.
        //
        // The frame ruler is therefore anchored on zero, which is not a frame - see MarkFrame for
        // what happens to the mark that lands there.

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

        /// <summary>
        /// The frame a grid mark is actually drawn on. Zero is not a frame and neither is anything
        /// the start pad puts before it, so every such mark collapses onto the timeline's first
        /// frame: a frame ruler reads 1, 50, 100, 150 rather than skipping its own beginning. Marks
        /// collapse, so a caller walking the grid must drop the duplicates - both drawers collect
        /// into a set, which does that for free.
        /// </summary>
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

    /// <summary>
    /// One redraw's ruler: the visible range plus the two steps, the finer of which always divides
    /// the coarser. <see cref="RawFirstFrame"/> is unsnapped - each caller snaps it to its OWN step,
    /// which is what keeps a label and the line under it on the same frame.
    /// </summary>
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