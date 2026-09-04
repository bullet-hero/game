using System.Collections.Generic;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> One bar/beat label: where it goes and what it counts. </summary>
    public readonly struct BarLabel
    {
        public readonly int Frame;

        /// <summary> One-based, the way an author says it out loud. </summary>
        public readonly int Bar;

        /// <summary> One-based within the bar. </summary>
        public readonly int Beat;

        public BarLabel(int frame, int bar, int beat)
        {
            Frame = frame;
            Bar = bar;
            Beat = beat;
        }
    }

    // BARS ARE THE ONE RULER THAT IS NOT AN ARITHMETIC PROGRESSION, and that is a property of the
    // data rather than a choice made here: framesPerBeat is fractional (BeatMath rounds each beat
    // off its segment's own start), and a level may carry several segments at different tempi with
    // holes between them. So there is no `first + k * step` to hand a drawer - a caller gets a LIST
    // of frames, and TimelineRulerMath's two steps mean nothing while this format is live.
    //
    // Which beats survive is decided by INDEX rather than by distance, so the answer does not change
    // as the viewport scrolls: picking greedily ("the next beat at least N frames along") would make
    // labels jump between two positions depending on where the sweep started.

    /// <summary> Thinning a beat grid down to what a ruler can legibly label. </summary>
    public static class TimelineBarRulerMath
    {
        /// <summary> Beats a bar is assumed to hold when the grid shows no downbeat to measure. </summary>
        public const int DefaultBeatsPerBar = 4;

        /// <summary>
        /// Numbers every beat in the grid: bar and beat within it, both one-based, counted from the
        /// start of the list. A grid that does not begin on a downbeat starts inside bar 1 - the
        /// alternative is a bar 0 that exists for a fraction of its length.
        /// </summary>
        public static void BuildNumbers(IReadOnlyList<TimelineBeat> beats, int[] bars, int[] beatsInBar)
        {
            var bar = 1;
            var beat = 1;

            for (var i = 0; i < beats.Count; i++)
            {
                if (i > 0)
                {
                    if (beats[i].IsDownbeat)
                    {
                        bar++;
                        beat = 1;
                    }
                    else
                    {
                        beat++;
                    }
                }

                bars[i] = bar;
                beatsInBar[i] = beat;
            }
        }

        /// <summary>
        /// How many beats one bar holds, measured off the first two downbeats the grid actually has.
        /// Falls back to <see cref="DefaultBeatsPerBar"/> - a value only used to decide when to stop
        /// labelling beats, never to place one.
        /// </summary>
        public static int MeasureBeatsPerBar(IReadOnlyList<TimelineBeat> beats)
        {
            var firstDownbeat = -1;
            for (var i = 0; i < beats.Count; i++)
            {
                if (!beats[i].IsDownbeat) continue;

                if (firstDownbeat < 0)
                {
                    firstDownbeat = i;
                    continue;
                }

                return i - firstDownbeat;
            }
            return DefaultBeatsPerBar;
        }

        /// <summary>
        /// The musical ladder - 1, 2, 4, 8 ... - which is what a bar count doubles along. It is a
        /// power of two rather than the 1/2/5 the frame ruler takes: a bar is not a decimal unit,
        /// and "every fifth bar" is a phrase nobody counts in.
        /// </summary>
        public static int SelectStride(float minUnits)
        {
            var stride = 1;
            while (stride < minUnits && stride < int.MaxValue / 2)
                stride *= 2;
            return stride;
        }

        /// <summary>
        /// Average frames between two neighbouring beats over the given index range - the local
        /// tempo, so a level whose segments differ still thins each stretch by what is on screen.
        /// Returns 0 when the range holds fewer than two beats.
        /// </summary>
        public static float MeasureFramesPerBeat(IReadOnlyList<TimelineBeat> beats, int firstIndex, int lastIndex)
        {
            if (lastIndex <= firstIndex) return 0f;

            var span = beats[lastIndex].Frame - beats[firstIndex].Frame;
            if (span <= 0) return 0f;

            return span / (float)(lastIndex - firstIndex);
        }
    }
}
