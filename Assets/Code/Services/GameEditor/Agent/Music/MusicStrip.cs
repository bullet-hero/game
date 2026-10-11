using System;
using System.Collections.Generic;
using System.Globalization;
using BH.SDK.Agent;
using BH.SDK.Agent.Imaging;
using BH.SDK.Models.Resources;
using BH.SDK.Services.AudioAnalysis;

namespace BH.Services.GameEditor.Agent.Music
{
    /// <summary> The <c>music.strip</c> picture: frames left to right; three band rows as heat, bar numbers,
    /// the beat grid, marker ticks and ticks where collider objects start. </summary>
    public static class MusicStrip
    {
        public static readonly Pixel Background = new(16, 16, 20, 255);
        public static readonly Pixel LowColor = new(80, 140, 255, 255);
        public static readonly Pixel MidColor = new(80, 220, 120, 255);
        public static readonly Pixel HighColor = new(240, 190, 70, 255);
        public static readonly Pixel BarColor = new(255, 255, 255, 255);
        public static readonly Pixel BarOverlay = new(255, 255, 255, 70);
        public static readonly Pixel BeatColor = new(130, 130, 140, 255);
        public static readonly Pixel MarkerColor = new(0, 220, 255, 255);
        public static readonly Pixel LabelColor = new(220, 220, 220, 255);

        /// <summary> The strip's height for any width. </summary>
        public static int Height => 3 * AgentRules.MusicStripBandHeight + LabelLane + 3 * AgentRules.MusicStripLaneHeight;

        private static int LabelLane => PixelFont.GlyphHeight + 2;

        /// <summary> Draws frames [<paramref name="from"/>, <paramref name="to"/>] at
        /// <paramref name="width"/> pixels. </summary>
        public static Raster Render(AudioMap map, AgentAudioPlacement placement, MusicGrid grid, int from, int to,
            int width, IReadOnlyList<int> markers, IReadOnlyList<int> hazards)
        {
            if (to < from) throw new ArgumentException($"to ({to}) is before from ({from}).");

            var raster = new Raster(width, Height);
            raster.Clear(Background);
            var frames = to - from + 1;
            var band = AgentRules.MusicStripBandHeight;

            for (var x = 0; x < width; x++)
            {
                var start = from + (int)Math.Floor(x * (double)frames / width);
                var end = Math.Max(start + 1, from + (int)Math.Floor((x + 1) * (double)frames / width));
                if (!Window(map, placement, start, end, out var first, out var last)) continue;

                Heat(raster, x, 0, band, Max(map.Envelopes.Low, first, last), LowColor);
                Heat(raster, x, band, band, Max(map.Envelopes.Mid, first, last), MidColor);
                Heat(raster, x, 2 * band, band, Max(map.Envelopes.High, first, last), HighColor);
            }

            var labelTop = 3 * band;
            var gridTop = labelTop + LabelLane;
            var markerTop = gridTop + AgentRules.MusicStripLaneHeight;
            var hazardTop = markerTop + AgentRules.MusicStripLaneHeight;
            var lane = AgentRules.MusicStripLaneHeight;
            var labelRight = -1;

            foreach (var beat in MusicBeats.Between(grid, from, to))
            {
                var x = X(beat.Frame, from, frames, width);
                if (beat.BeatInBar != 1)
                {
                    raster.FillRect(x, gridTop + lane / 2, 1, lane - lane / 2, BeatColor);
                    continue;
                }

                raster.FillRect(x, 0, 1, labelTop, BarOverlay);
                raster.FillRect(x, gridTop, 1, lane, BarColor);

                var text = beat.Bar.ToString(CultureInfo.InvariantCulture);
                if (x <= labelRight) continue;
                PixelFont.Draw(raster, text, x + 1, labelTop + 1, LabelColor);
                labelRight = x + 1 + PixelFont.MeasureWidth(text) + PixelFont.Advance;
            }

            Ticks(raster, markers, from, to, frames, width, markerTop, lane, MarkerColor);
            Ticks(raster, hazards, from, to, frames, width, hazardTop, lane, AgentRules.HazardColor);
            return raster;
        }

        /// <summary> The legend line of a strip. </summary>
        public static string Legend(int from, int to, int width, bool levelGrid)
        {
            var perPixel = (to - from + 1) / (double)width;
            return string.Format(CultureInfo.InvariantCulture,
                "frames {0}-{1} left to right, {2:0.##} frames per pixel. Rows top to bottom: low (blue), mid " +
                "(green) and high (amber) band loudness, brighter = louder; bar numbers; the beat grid ({3}: " +
                "white bar lines, grey beat ticks); markers (cyan ticks); red ticks where collider objects start.",
                from, to, perPixel, levelGrid ? "the level's" : "the analysed tempo, the level has none here");
        }

        private static bool Window(AudioMap map, AgentAudioPlacement placement, int start, int end, out int first,
            out int last)
        {
            var rate = map.EnvelopeRate > 0 ? map.EnvelopeRate : AudioAnalysisRules.EnvelopeRate;
            var from = placement.ClipSecondsOf(start);
            var to = placement.ClipSecondsOf(end);
            first = Math.Max(0, (int)Math.Floor(from * rate));
            last = Math.Min(map.Envelopes.Low.Length, Math.Max(first + 1, (int)Math.Ceiling(to * rate)));
            return to > 0 && last > first;
        }

        private static int Max(byte[] envelope, int first, int last)
        {
            var max = 0;
            if (envelope == null) return max;
            for (var i = first; i < last && i < envelope.Length; i++)
                if (envelope[i] > max)
                    max = envelope[i];
            return max;
        }

        private static void Heat(Raster raster, int x, int top, int height, int value, Pixel color)
        {
            var heat = Pixel.Lerp(Background, color, value / 255f);
            raster.FillRect(x, top, 1, height - 1, heat);
        }

        private static void Ticks(Raster raster, IReadOnlyList<int> ticks, int from, int to, int frames, int width,
            int top, int height, Pixel color)
        {
            if (ticks == null) return;
            foreach (var frame in ticks)
                if (frame >= from && frame <= to)
                    raster.FillRect(X(frame, from, frames, width), top + 1, 1, height - 2, color);
        }

        private static int X(int frame, int from, int frames, int width)
            => Math.Min(width - 1, (int)((frame - from) * (double)width / frames));
    }
}
