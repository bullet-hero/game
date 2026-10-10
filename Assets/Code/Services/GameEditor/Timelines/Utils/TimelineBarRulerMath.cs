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

    // Bars are not an arithmetic progression (fractional framesPerBeat, several tempi with holes), so a
    // caller gets a LIST and TimelineRulerMath's steps mean nothing. Beats are thinned by INDEX, not
    // distance, so labels do not move as the viewport scrolls.

    /// <summary> Thinning a beat grid down to what a ruler can legibly label. </summary>
    public static class TimelineBarRulerMath
    {
        /// <summary> Beats a bar is assumed to hold when the grid shows no downbeat to measure. </summary>
        public const int DefaultBeatsPerBar = 4;

        /// <summary> Numbers every beat: bar and beat within it, one-based, from the start of the list. A
        /// grid not starting on a downbeat starts inside bar 1 (not a bar 0 that exists for a fraction).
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

        /// <summary> Beats per bar, measured off the first two downbeats; falls back to <see
        /// cref="DefaultBeatsPerBar"/>, which only decides when to stop labelling beats, never places one.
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

        /// <summary> The musical ladder 1, 2, 4, 8 ...: a bar is not a decimal unit, and nobody counts
        /// "every fifth bar". </summary>
        public static int SelectStride(float minUnits)
        {
            var stride = 1;
            while (stride < minUnits && stride < int.MaxValue / 2)
                stride *= 2;
            return stride;
        }

        /// <summary> Average frames between neighbouring beats over an index range (the local tempo); 0 for
        /// fewer than two beats. </summary>
        public static float MeasureFramesPerBeat(IReadOnlyList<TimelineBeat> beats, int firstIndex, int lastIndex)
        {
            if (lastIndex <= firstIndex) return 0f;

            var span = beats[lastIndex].Frame - beats[firstIndex].Frame;
            if (span <= 0) return 0f;

            return span / (float)(lastIndex - firstIndex);
        }
    }
}
