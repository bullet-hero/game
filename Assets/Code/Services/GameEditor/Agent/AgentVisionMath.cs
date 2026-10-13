using System;
using System.Collections.Generic;
using BH.SDK.Agent;
using BH.SDK.Models.Resources;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> A world rect mapped onto an image: y up in the world, y down in the image. </summary>
    public readonly struct SchematicView
    {
        /// <summary> Left edge of the world rect. </summary>
        public readonly float MinX;

        /// <summary> Bottom edge of the world rect. </summary>
        public readonly float MinY;

        /// <summary> Width of the world rect. </summary>
        public readonly float Width;

        /// <summary> Height of the world rect. </summary>
        public readonly float Height;

        /// <summary> Image width in pixels. </summary>
        public readonly int PixelWidth;

        /// <summary> Image height in pixels. </summary>
        public readonly int PixelHeight;

        public SchematicView(float minX, float minY, float width, float height, int pixelWidth, int pixelHeight)
        {
            MinX = minX;
            MinY = minY;
            Width = width;
            Height = height;
            PixelWidth = pixelWidth;
            PixelHeight = pixelHeight;
        }

        /// <summary> The view of a world rect whose longest image side is <paramref name="longestSide"/>,
        /// the other side following the rect's aspect (at least one pixel). </summary>
        public static SchematicView Fit(float minX, float minY, float width, float height, int longestSide)
        {
            if (!(width > 0f) || !(height > 0f)) throw new ArgumentException("The rect must have an area.");
            if (longestSide < 1) throw new ArgumentOutOfRangeException(nameof(longestSide));

            int pixelWidth, pixelHeight;
            if (width >= height)
            {
                pixelWidth = longestSide;
                pixelHeight = Math.Max(1, (int)Math.Round(longestSide * height / width));
            }
            else
            {
                pixelHeight = longestSide;
                pixelWidth = Math.Max(1, (int)Math.Round(longestSide * width / height));
            }

            return new SchematicView(minX, minY, width, height, pixelWidth, pixelHeight);
        }

        /// <summary> Where a world point lands in the image, in pixels from the top-left corner. </summary>
        public float2 ToPixel(float2 world) => new(
            (world.x - MinX) / Width * PixelWidth,
            (MinY + Height - world.y) / Height * PixelHeight);
    }

    /// <summary> The geometry the vision reads share, free of the frame so it can be tested. </summary>
    public static class AgentVisionMath
    {
        /// <summary> The longest image side to draw: the request, else the limit, kept within
        /// [<see cref="AgentRules.MinImageSide"/>, <paramref name="maxSide"/>]. </summary>
        public static int LongestSide(int? requested, int maxSide)
        {
            maxSide = Math.Max(AgentRules.MinImageSide, maxSide);
            var side = requested ?? maxSide;
            return Math.Min(maxSide, Math.Max(AgentRules.MinImageSide, side));
        }

        /// <summary> The four corners of a composed rect, counter-clockwise from its lower-left. </summary>
        public static void Corners(in RectTransform2D transform, Span<float2> corners)
        {
            corners[0] = transform.GetAlignmentPoint(new float2(0f, 0f));
            corners[1] = transform.GetAlignmentPoint(new float2(1f, 0f));
            corners[2] = transform.GetAlignmentPoint(new float2(1f, 1f));
            corners[3] = transform.GetAlignmentPoint(new float2(0f, 1f));
        }

        /// <summary> The axis-aligned box around the points. </summary>
        public static void Bounds(ReadOnlySpan<float2> points, out float2 min, out float2 max)
        {
            min = new float2(float.MaxValue);
            max = new float2(float.MinValue);
            foreach (var point in points)
            {
                min = math.min(min, point);
                max = math.max(max, point);
            }
        }

        /// <summary> Whether the convex quad <paramref name="quad"/> (corners in order, either winding) holds
        /// every one of <paramref name="points"/>, edges included up to a hair. </summary>
        public static bool Holds(ReadOnlySpan<float2> quad, ReadOnlySpan<float2> points)
        {
            var sign = 0f;
            for (var i = 0; i < quad.Length; i++)
            {
                var a = quad[i];
                var edge = quad[(i + 1) % quad.Length] - a;
                for (var k = 0; k < points.Length; k++)
                {
                    var side = edge.x * (points[k].y - a.y) - edge.y * (points[k].x - a.x);
                    if (math.abs(side) <= 1e-5f * math.max(1f, math.lengthsq(edge))) continue;
                    if (sign == 0f) sign = math.sign(side);
                    else if (math.sign(side) != sign) return false;
                }
            }

            return true;
        }

        /// <summary> Whether two closed boxes share any point. </summary>
        public static bool Overlaps(float2 aMin, float2 aMax, float2 bMin, float2 bMax)
            => aMin.x <= bMax.x && bMin.x <= aMax.x && aMin.y <= bMax.y && bMin.y <= aMax.y;

        /// <summary> Where a label of <paramref name="size"/> wanted at <paramref name="at"/> (its top-left
        /// pixel) can go without touching one already <paramref name="placed"/>: there, or up to
        /// <paramref name="tries"/> rows lower. False when every row is taken or leaves the image. </summary>
        public static bool TryPlaceLabel(List<int4> placed, int2 at, int2 size, int imageHeight, int tries,
            out int2 position)
        {
            for (var attempt = 0; attempt <= tries; attempt++)
            {
                position = new int2(at.x, at.y + attempt * (size.y + 1));
                if (position.y + size.y > imageHeight) break;

                var box = new int4(position.x, position.y, position.x + size.x, position.y + size.y);
                var free = true;

                foreach (var other in placed)
                {
                    if (box.x > other.z || other.x > box.z || box.y > other.w || other.y > box.w) continue;

                    free = false;
                    break;
                }

                if (!free) continue;

                placed.Add(box);
                return true;
            }

            position = at;
            return false;
        }

        /// <summary> Draw order of two shapes by frame depth: the authored layer times
        /// <c>ValueRules.LayerCoefficient</c> plus the game's tie-break. The farther one comes first, so the
        /// upper of two overlapping shapes is drawn last. </summary>
        public static int FartherFirst(float depthA, float depthB) => depthB.CompareTo(depthA);

        /// <summary> The mean of four corner colours, one per matrix column. </summary>
        public static float4 MeanColor(in float4x4 corners)
            => (corners.c0 + corners.c1 + corners.c2 + corners.c3) * 0.25f;

        /// <summary> A 0-1 colour as a pixel, its alpha scaled by <paramref name="alphaScale"/>. </summary>
        public static Pixel ToPixel(float4 color, float alphaScale)
            => new(ToByte(color.x), ToByte(color.y), ToByte(color.z), ToByte(color.w * alphaScale));

        /// <summary> A pixel with the same colour and full alpha. </summary>
        public static Pixel Opaque(Pixel pixel) => new(pixel.r, pixel.g, pixel.b, 255);

        /// <summary> Black or white, whichever reads better over <paramref name="background"/>. </summary>
        public static Pixel Contrast(Pixel background)
            => background.r * 0.299f + background.g * 0.587f + background.b * 0.114f > 140f
                ? new Pixel(0, 0, 0, 255)
                : new Pixel(255, 255, 255, 255);

        /// <summary> Where a world point lands on a grid laid over the camera rect, rotation included:
        /// (0, 0) is the grid's top-left corner. </summary>
        public static float2 ToCameraGrid(in RectTransform2D camera, float2 world, int width, int height)
        {
            var size = math.abs(camera.FullSize);
            if (size.x <= 0f || size.y <= 0f) return new float2(-1f);

            math.sincos(-camera.rotation, out var sin, out var cos);
            var offset = world - camera.GetCenterPoint();
            var local = new float2(offset.x * cos - offset.y * sin, offset.x * sin + offset.y * cos);

            return new float2((local.x / size.x + 0.5f) * width, (0.5f - local.y / size.y) * height);
        }

        /// <summary> The edges of a triangle set that belong to one triangle only: its outline, without the
        /// seams between its triangles. Endpoints are matched to <paramref name="tolerance"/>. </summary>
        public static List<(float2 A, float2 B)> BoundaryEdges(
            IReadOnlyList<(float2 A, float2 B, float2 C)> triangles, float tolerance = 1e-4f)
        {
            var counts = new Dictionary<(long, long, long, long), int>();
            var edges = new List<(float2 A, float2 B)>();
            var keys = new List<(long, long, long, long)>();

            foreach (var (a, b, c) in triangles)
            {
                Count(a, b);
                Count(b, c);
                Count(c, a);
            }

            var result = new List<(float2 A, float2 B)>();
            for (var i = 0; i < edges.Count; i++)
                if (counts[keys[i]] == 1)
                    result.Add(edges[i]);

            return result;

            void Count(float2 from, float2 to)
            {
                var key = Key(from, to, tolerance);
                if (counts.TryGetValue(key, out var count))
                {
                    counts[key] = count + 1;
                    return;
                }

                counts[key] = 1;
                keys.Add(key);
                edges.Add((from, to));
            }
        }

        /// <summary> The frames <c>frame.stats</c> samples: <paramref name="from"/> to <paramref name="to"/>
        /// by <paramref name="step"/>, the step widened until at most <paramref name="maxSamples"/> fit.
        /// </summary>
        public static List<int> SampleFrames(int from, int to, int step, int maxSamples, out int usedStep)
        {
            if (to < from) throw new ArgumentException("to is before from.");
            if (maxSamples < 1) throw new ArgumentOutOfRangeException(nameof(maxSamples));

            usedStep = Math.Max(1, step);
            var span = to - from;
            if (span / usedStep + 1 > maxSamples)
                usedStep = maxSamples == 1 ? span + 1 : (span + maxSamples - 2) / (maxSamples - 1);

            var frames = new List<int>();
            for (var frame = from; frame <= to; frame += usedStep) frames.Add(frame);
            return frames;
        }

        private static (long, long, long, long) Key(float2 from, float2 to, float tolerance)
        {
            long ax = (long)Math.Round(from.x / tolerance), ay = (long)Math.Round(from.y / tolerance);
            long bx = (long)Math.Round(to.x / tolerance), by = (long)Math.Round(to.y / tolerance);
            return ax < bx || (ax == bx && ay <= by) ? (ax, ay, bx, by) : (bx, by, ax, ay);
        }

        private static byte ToByte(float value) => (byte)Math.Round(Math.Min(1f, Math.Max(0f, value)) * 255f);
    }
}