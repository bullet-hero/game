using System;
using System.Collections.Generic;
using BH.SDK.Agent.Imaging;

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
    }
}
