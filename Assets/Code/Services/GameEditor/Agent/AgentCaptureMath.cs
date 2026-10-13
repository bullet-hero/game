using System;
using System.Collections.Generic;
using BH.SDK.Agent.Imaging;
using BH.SDK.Models.Resources;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> The pure arithmetic of captures: image sizes from the level camera's aspect, the frames a
    /// filmstrip takes, the cell that keeps a whole sheet inside the image limit, and the row flip.
    /// </summary>
    public static class AgentCaptureMath
    {
        /// <summary> Used when the level camera reports no usable aspect. </summary>
        public const float FallbackAspect = 16f / 9f;

        /// <summary> A width and height whose longest side is <paramref name="side"/> at
        /// <paramref name="aspect"/> (width over height). </summary>
        public static void ImageSize(int side, float aspect, out int width, out int height)
        {
            side = Math.Max(1, side);
            aspect = UsableAspect(aspect);

            if (aspect >= 1f)
            {
                width = side;
                height = Math.Max(1, (int)Math.Round(side / aspect));
            }
            else
            {
                height = side;
                width = Math.Max(1, (int)Math.Round(side * aspect));
            }
        }

        /// <summary> <paramref name="aspect"/>, or <see cref="FallbackAspect"/> when it is not a positive
        /// finite number. </summary>
        public static float UsableAspect(float aspect)
            => aspect > 0f && !float.IsInfinity(aspect) ? aspect : FallbackAspect;

        /// <summary> <paramref name="count"/> frames spread evenly from <paramref name="from"/> to
        /// <paramref name="to"/>, both included, ascending and without repeats (a short range gives fewer).
        /// </summary>
        public static List<int> SpreadFrames(int from, int to, int count)
        {
            if (to < from) (from, to) = (to, from);
            count = Math.Max(1, count);

            var frames = new List<int>(count);
            if (count == 1 || from == to)
            {
                frames.Add(from);
                return frames;
            }

            var span = (double)(to - from);
            for (var i = 0; i < count; i++)
            {
                var frame = from + (int)Math.Round(span * i / (count - 1));
                if (frames.Count == 0 || frames[frames.Count - 1] != frame) frames.Add(frame);
            }

            return frames;
        }

        // Lockstep: ContactSheet.Compose - columns, padding and the label row are measured as it lays out.

        /// <summary> The cell size for <paramref name="count"/> captures so that the
        /// <see cref="ContactSheet"/> built from them fits <paramref name="side"/> on both axes. </summary>
        public static void SheetCell(int count, int side, float aspect, out int columns, out int cellWidth,
            out int cellHeight)
        {
            count = Math.Max(1, count);
            aspect = UsableAspect(aspect);
            columns = Math.Min(count, (int)Math.Ceiling(Math.Sqrt(count)));
            var rows = (count + columns - 1) / columns;

            const int padding = ContactSheet.DefaultPadding;
            var labelHeight = padding + PixelFont.MeasureHeight();

            var byWidth = (side - (columns + 1) * padding) / columns;
            var byHeight = (side - (rows + 1) * padding) / rows - labelHeight;

            cellWidth = Math.Max(1, Math.Min(byWidth, (int)Math.Floor(byHeight * aspect)));
            cellHeight = Math.Max(1, Math.Min(byHeight, (int)Math.Round(cellWidth / aspect)));
        }

        /// <summary> RGBA rows bottom-up (a GPU readback) into a new buffer with row 0 on top (a
        /// <see cref="Raster"/>); <paramref name="opaque"/> also sets every alpha to 255. </summary>
        public static byte[] FlipRows(byte[] rgba, int width, int height, bool opaque = false)
        {
            var stride = width * Raster.BytesPerPixel;
            if (rgba == null || rgba.Length < stride * height)
                throw new ArgumentException($"Expected at least {stride * height} bytes.", nameof(rgba));

            var flipped = new byte[stride * height];
            for (var y = 0; y < height; y++)
                Buffer.BlockCopy(rgba, (height - 1 - y) * stride, flipped, y * stride, stride);

            if (opaque)
                for (var i = Raster.BytesPerPixel - 1; i < flipped.Length; i += Raster.BytesPerPixel)
                    flipped[i] = 255;

            return flipped;
        }

        /// <summary> How a capture differs from a reference picture laid over a quad of the world. </summary>
        public readonly struct Comparison
        {
            /// <summary> Mean difference over the compared pixels, 0 (same) to 1. </summary>
            public readonly float Mean;

            /// <summary> Share of the compared pixels that differ by more than
            /// <see cref="CompareThreshold"/>. </summary>
            public readonly float Over;

            /// <summary> Capture pixels inside the quad. </summary>
            public readonly int Pixels;

            public Comparison(float mean, float over, int pixels)
            {
                Mean = mean;
                Over = over;
                Pixels = pixels;
            }
        }

        /// <summary> A pixel differing by more than this (0-1, the mean over r, g and b) is marked. </summary>
        public const float CompareThreshold = 0.1f;

        /// <summary> Compares <paramref name="capture"/> (row 0 on top, framing the world rect
        /// <paramref name="view"/>: x, y of its lower-left corner, width, height) with
        /// <paramref name="reference"/> stretched over the quad <paramref name="corners"/> (lower-left,
        /// lower-right, upper-right, upper-left), and tints the differing pixels magenta in place. </summary>
        public static Comparison Compare(Raster capture, float4 view, ReadOnlySpan<float2> corners, Raster reference)
        {
            var origin = corners[0];
            var right = corners[1] - origin;
            var up = corners[3] - origin;
            var det = right.x * up.y - right.y * up.x;
            if (math.abs(det) < 1e-12f || reference.Width == 0 || reference.Height == 0)
                return new Comparison(0f, 0f, 0);

            var sum = 0.0;
            var over = 0;
            var count = 0;
            for (var y = 0; y < capture.Height; y++)
            for (var x = 0; x < capture.Width; x++)
            {
                var world = new float2(view.x + (x + 0.5f) / capture.Width * view.z,
                    view.y + view.w - (y + 0.5f) / capture.Height * view.w);
                var d = world - origin;
                var u = (d.x * up.y - d.y * up.x) / det;
                var v = (right.x * d.y - right.y * d.x) / det;
                if (u < 0f || u >= 1f || v < 0f || v >= 1f) continue;

                var rx = Math.Min(reference.Width - 1, (int)(u * reference.Width));
                var ry = Math.Min(reference.Height - 1, (int)((1f - v) * reference.Height));
                var a = capture.GetPixel(x, y);
                var b = reference.GetPixel(rx, ry);
                var diff = (Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b)) / (3f * 255f);
                sum += diff;
                count++;
                if (diff <= CompareThreshold) continue;

                over++;
                capture.BlendPixel(x, y, new Pixel(255, 0, 255, (byte)Math.Min(255, 80 + (int)(diff * 350))));
            }

            return count == 0
                ? new Comparison(0f, 0f, 0)
                : new Comparison((float)(sum / count), (float)over / count, count);
        }
    }
}