using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BH.SDK.Agent;
using BH.SDK.Rules;
using BH.SDK.Services.AudioAnalysis;

namespace BH.Services.GameEditor.Agent.Music
{
    /// <summary> The rows of <c>music.table</c>: one per bar or beat of a grid, each with the mean band
    /// loudness (0-9), the onset count per band and the frame of the strongest onset. </summary>
    public static class MusicTable
    {
        public const string Legend =
            "L/M/H = mean low/mid/high band loudness 0-9; low/mid/high = onsets per band; peak = frame of the " +
            "strongest onset (- for none); \"no audio\" = the row lies outside the clip.";

        /// <summary> Rows whose first beat lies in [<paramref name="from"/>, <paramref name="to"/>]; a bar
        /// row spans its whole bar. </summary>
        public static List<string> Rows(AudioMap map, AgentAudioPlacement placement, MusicGrid grid, int from,
            int to, bool byBeat)
        {
            var rows = new List<string>();
            // Bars are grouped from the grid's start: a range opening mid-bar never makes a bar of its tail.
            var beats = byBeat
                ? MusicBeats.Between(grid, from, to)
                : MusicBeats.Between(grid, FrameRules.MinFrame, FrameRules.MaxFrame);

            for (var i = 0; i < beats.Count; i++)
            {
                var first = beats[i];
                if (first.Frame > to) break;

                var end = first.End;
                if (!byBeat)
                {
                    while (i + 1 < beats.Count && beats[i + 1].Bar == first.Bar &&
                           beats[i + 1].Segment == first.Segment)
                        end = beats[++i].End;
                    if (first.Frame < from) continue;
                }

                var label = byBeat
                    ? "beat " + Number(first.GlobalBeat) + " " + first.BarBeat
                    : "bar " + Number(first.Bar);
                rows.Add(label + " | f " + Number(first.Frame) + " | " + Cells(map, placement, first.Frame, end));
            }

            return rows;
        }

        /// <summary> The loudness, onset and peak cells of the frames [<paramref name="start"/>,
        /// <paramref name="end"/>). </summary>
        public static string Cells(AudioMap map, AgentAudioPlacement placement, int start, int end)
        {
            var from = placement.ClipSecondsOf(start);
            var to = placement.ClipSecondsOf(Math.Max(end, start + 1));
            var envelopes = map.Envelopes;
            var rate = map.EnvelopeRate > 0 ? map.EnvelopeRate : AudioAnalysisRules.EnvelopeRate;
            var length = envelopes.Low.Length;

            var first = Math.Max(0, (int)Math.Floor(from * rate));
            var last = Math.Min(length, (int)Math.Ceiling(to * rate));
            if (last <= first || to <= 0) return "no audio";

            var builder = new StringBuilder(64);
            builder.Append('L').Append(Level(envelopes.Low, first, last))
                .Append(" M").Append(Level(envelopes.Mid, first, last))
                .Append(" H").Append(Level(envelopes.High, first, last));

            var peak = 0f;
            var peakSeconds = double.NaN;
            builder.Append(" | low ").Append(Count(map.Onsets.Low, from, to, ref peak, ref peakSeconds))
                .Append(" mid ").Append(Count(map.Onsets.Mid, from, to, ref peak, ref peakSeconds))
                .Append(" high ").Append(Count(map.Onsets.High, from, to, ref peak, ref peakSeconds));

            builder.Append(" | peak ");
            builder.Append(double.IsNaN(peakSeconds) ? "-" : "f " + Number(placement.FrameOf(peakSeconds)));
            return builder.ToString();
        }

        /// <summary> The mean of <paramref name="envelope"/> over [first, last) on the 0-9 scale. </summary>
        public static int Level(byte[] envelope, int first, int last)
        {
            if (envelope == null || last > envelope.Length || last <= first) return 0;

            long sum = 0;
            for (var i = first; i < last; i++) sum += envelope[i];
            var mean = sum / (double)(last - first);
            return Math.Min(9, (int)(mean * 10 / 256));
        }

        /// <summary> Index of the first onset at or after <paramref name="seconds"/>. </summary>
        public static int LowerBound(List<AudioOnset> onsets, double seconds)
        {
            int low = 0, high = onsets.Count;
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (onsets[middle].Seconds < seconds) low = middle + 1;
                else high = middle;
            }

            return low;
        }

        private static int Count(List<AudioOnset> onsets, double from, double to, ref float peak,
            ref double peakSeconds)
        {
            if (onsets == null) return 0;

            var count = 0;
            for (var i = LowerBound(onsets, from); i < onsets.Count && onsets[i].Seconds < to; i++)
            {
                count++;
                if (onsets[i].Strength <= peak) continue;
                peak = onsets[i].Strength;
                peakSeconds = onsets[i].Seconds;
            }

            return count;
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}