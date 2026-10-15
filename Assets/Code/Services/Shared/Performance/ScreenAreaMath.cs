using System;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.Shared.Performance
{
    /// <summary> A shape's mesh in its own unit rect space, reduced to what its screen area needs. </summary>
    public readonly struct ShapeFootprint
    {
        /// <summary> The mesh's triangles, three points each. </summary>
        public readonly float2[] Triangles;

        /// <summary> Summed triangle area in unit space. </summary>
        public readonly float UnitArea;

        /// <summary> Lower corner of the mesh's bounds in unit space. </summary>
        public readonly float2 Min;

        /// <summary> Upper corner of the mesh's bounds in unit space. </summary>
        public readonly float2 Max;

        /// <summary> Measured from a flat triangle list. </summary>
        public ShapeFootprint(float2[] triangles)
        {
            Triangles = triangles;
            UnitArea = 0f;
            Min = new float2(float.MaxValue);
            Max = new float2(float.MinValue);

            for (var i = 0; i + 2 < triangles.Length; i += 3)
            {
                UnitArea += ScreenAreaMath.TriangleArea(triangles[i], triangles[i + 1], triangles[i + 2]);
                for (var j = 0; j < 3; j++)
                {
                    Min = math.min(Min, triangles[i + j]);
                    Max = math.max(Max, triangles[i + j]);
                }
            }
        }

        /// <summary> The unit quad, what a shape with no triangles of its own draws. </summary>
        public static ShapeFootprint UnitQuad => new(new[]
        {
            new float2(-0.5f, -0.5f), new float2(0.5f, -0.5f), new float2(0.5f, 0.5f),
            new float2(-0.5f, -0.5f), new float2(0.5f, 0.5f), new float2(-0.5f, 0.5f),
        });
    }

    // The mapping is CollisionUtils.LocalToGlobalFast's, the one the renderer applies to a mesh, followed by
    // the camera rect's inverse. Area is a share of the camera rect: 1 is the full screen.

    /// <summary> How much of the screen a shape covers, clipped to it. Pure, main-thread free. </summary>
    public static class ScreenAreaMath
    {
        /// <summary> Share of the camera rect the shape covers; overlap with other shapes is not removed. </summary>
        public static float ShapeArea(in ShapeFootprint footprint, in RectTransform2D shape, in RectTransform2D camera)
        {
            if (footprint.Triangles == null || footprint.Triangles.Length < 3) return 0f;

            var cameraSize = math.abs(camera.FullSize);
            if (cameraSize.x <= 0f || cameraSize.y <= 0f) return 0f;

            var map = new Mapping(shape, camera, cameraSize);

            var a = map.Apply(footprint.Min);
            var b = map.Apply(new float2(footprint.Max.x, footprint.Min.y));
            var c = map.Apply(footprint.Max);
            var d = map.Apply(new float2(footprint.Min.x, footprint.Max.y));
            var min = math.min(math.min(a, b), math.min(c, d));
            var max = math.max(math.max(a, b), math.max(c, d));

            if (max.x <= 0f || max.y <= 0f || min.x >= 1f || min.y >= 1f) return 0f;

            var fullSize = shape.FullSize;
            if (min.x >= 0f && min.y >= 0f && max.x <= 1f && max.y <= 1f)
                return footprint.UnitArea * math.abs(fullSize.x * fullSize.y) / (cameraSize.x * cameraSize.y);

            var area = 0f;
            var triangles = footprint.Triangles;
            for (var i = 0; i + 2 < triangles.Length; i += 3)
                area += ClippedTriangleArea(map.Apply(triangles[i]), map.Apply(triangles[i + 1]),
                    map.Apply(triangles[i + 2]));
            return area;
        }

        /// <summary> Unsigned area of a triangle. </summary>
        public static float TriangleArea(float2 a, float2 b, float2 c)
            => math.abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * 0.5f;

        /// <summary> Area of the part of a triangle inside the unit square [0, 1]². </summary>
        public static float ClippedTriangleArea(float2 a, float2 b, float2 c)
        {
            Span<float2> polygon = stackalloc float2[MaxClipped];
            Span<float2> scratch = stackalloc float2[MaxClipped];
            polygon[0] = a;
            polygon[1] = b;
            polygon[2] = c;
            var count = 3;

            count = Clip(polygon, count, scratch, 0, false);
            count = Clip(scratch, count, polygon, 0, true);
            count = Clip(polygon, count, scratch, 1, false);
            count = Clip(scratch, count, polygon, 1, true);

            var twice = 0f;
            for (var i = 0; i < count; i++)
            {
                var p = polygon[i];
                var q = polygon[(i + 1) % count];
                twice += p.x * q.y - q.x * p.y;
            }

            return math.abs(twice) * 0.5f;
        }

        // A triangle clipped by four half-planes has at most seven vertices.
        private const int MaxClipped = 8;

        // Sutherland-Hodgman against one edge of the unit square: axis 0 is x, 1 is y; upper keeps <= 1.
        private static int Clip(Span<float2> input, int count, Span<float2> output, int axis, bool upper)
        {
            var written = 0;
            for (var i = 0; i < count; i++)
            {
                var current = input[i];
                var next = input[(i + 1) % count];
                var currentIn = Inside(current, axis, upper);
                var nextIn = Inside(next, axis, upper);

                if (currentIn) output[written++] = current;
                if (currentIn != nextIn) output[written++] = Intersect(current, next, axis, upper ? 1f : 0f);
            }

            return written;
        }

        private static bool Inside(float2 p, int axis, bool upper) => upper ? p[axis] <= 1f : p[axis] >= 0f;

        private static float2 Intersect(float2 from, float2 to, int axis, float edge)
        {
            var t = (edge - from[axis]) / (to[axis] - from[axis]);
            return math.lerp(from, to, t);
        }

        private readonly struct Mapping
        {
            private readonly float2 _pivotOffset;
            private readonly float2 _fullSize;
            private readonly float2 _position;
            private readonly float _sin;
            private readonly float _cos;
            private readonly float2 _cameraCenter;
            private readonly float2 _cameraSize;
            private readonly float _cameraSin;
            private readonly float _cameraCos;

            public Mapping(in RectTransform2D shape, in RectTransform2D camera, float2 cameraSize)
            {
                _pivotOffset = shape.pivot - 0.5f;
                _fullSize = shape.FullSize;
                _position = shape.position;
                math.sincos(shape.rotation, out _sin, out _cos);
                _cameraCenter = camera.GetCenterPoint();
                _cameraSize = cameraSize;
                math.sincos(-camera.rotation, out _cameraSin, out _cameraCos);
            }

            public float2 Apply(float2 local)
            {
                var scaled = (local - _pivotOffset) * _fullSize;
                var world = new float2(scaled.x * _cos - scaled.y * _sin, scaled.x * _sin + scaled.y * _cos) + _position;
                var offset = world - _cameraCenter;
                var view = new float2(offset.x * _cameraCos - offset.y * _cameraSin,
                    offset.x * _cameraSin + offset.y * _cameraCos);
                return view / _cameraSize + 0.5f;
            }
        }
    }
}
