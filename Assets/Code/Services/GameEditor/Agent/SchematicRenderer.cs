using System;
using System.Collections.Generic;
using BH.Core.Models.Primitives;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.GamePlayer;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Utils;
using BH.SDK.Agent;
using BH.SDK.Agent.Imaging;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.Shared.Collections;
using BH.Services.Shared;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> One drawn schematic and what went into it. </summary>
    public sealed class SchematicImage
    {
        public Raster Raster;
        public SchematicView View;
        public int Shapes;
        public int Colliders;
        public int Labels;
        public int LabelsSkipped;
    }

    /// <summary> What <c>frame.stats</c> counts at one frame. </summary>
    public struct FrameSample
    {
        public int Frame;
        public int Active;
        public int Shapes;
        public int Colliders;
        public float HazardPercent;
    }

    // Shapes only: texts and effects are drawn by their own providers, from data this view does not rebuild.

    /// <summary> Draws a probed frame as flat geometry - shape fills, collider outlines, ids and the camera
    /// rect - and measures one for <c>frame.stats</c>. Main thread only. </summary>
    public sealed class SchematicRenderer
    {
        // Three quarters: an overlap still shows both shapes, and the upper one dominates, so draw order reads.
        private const float FillAlpha = 0.75f;
        private const int LabelRowTries = 3;

        private static readonly (float2, float2, float2)[] UnitQuad =
        {
            (new float2(-0.5f, -0.5f), new float2(0.5f, -0.5f), new float2(0.5f, 0.5f)),
            (new float2(-0.5f, -0.5f), new float2(0.5f, 0.5f), new float2(-0.5f, 0.5f)),
        };

        private static readonly Pixel Covered = new(255, 255, 255, 255);

        private readonly AgentFrameProbe _probe;
        private readonly RegistryManager _registries;
        private readonly GameData _gameData;

        private readonly List<int> _order = new();
        private readonly List<int4> _placedLabels = new();
        private readonly List<(float2, float2, float2)> _triangles = new();
        private readonly Dictionary<ShapeId, List<(float2 A, float2 B)>> _outlines = new();
        private Raster _coverage;

        public SchematicRenderer(AgentFrameProbe probe, RegistryManager registries, GameData gameData)
        {
            _probe = probe;
            _registries = registries;
            _gameData = gameData;
        }

        /// <summary> The camera rect's axis-aligned box at <paramref name="frame"/>, in world units. </summary>
        public void CameraBounds(int frame, out float2 min, out float2 max)
        {
            _probe.Build(frame);
            Span<float2> corners = stackalloc float2[4];
            AgentVisionMath.Corners(_probe.Frame.FrameInstances.CameraTransform, corners);
            AgentVisionMath.Bounds(corners, out min, out max);
        }

        /// <summary> Draws <paramref name="frame"/> over <paramref name="view"/>'s world rect. </summary>
        public SchematicImage Render(int frame, SchematicView view, bool labels)
        {
            _probe.Build(frame);
            _outlines.Clear();

            ref var built = ref _probe.Frame;
            ref var ids = ref built.FrameIds;
            ref var instances = ref built.FrameInstances;
            ref var shapes = ref built.FrameShapeInstances;
            var composite = _gameData.LevelState.CompositeShapes.CompositeShapes;

            var image = new SchematicImage { Raster = new Raster(view.PixelWidth, view.PixelHeight), View = view };
            var raster = image.Raster;
            var background = AgentVisionMath.Opaque(AgentVisionMath.ToPixel(built.FrameBackground.Value, 1f));
            raster.Clear(background);

            CollectShapes(ref built);

            foreach (var shapeIndex in _order)
            {
                if (!shapes.ShapeVisibles[shapeIndex]) continue;

                var color = AgentVisionMath.ToPixel(
                    AgentVisionMath.MeanColor(shapes.ShapeColorMatrices[shapeIndex]), FillAlpha);
                var matrix = shapes.ShapeMatrices[shapeIndex];
                var seen = false;

                foreach (var (a, b, c) in MeshTriangles(composite, shapes.MeshIds[shapeIndex],
                             shapes.ColliderIds[shapeIndex]))
                {
                    var pa = view.ToPixel(math.mul(matrix, new float4(a, 0f, 1f)).xy);
                    var pb = view.ToPixel(math.mul(matrix, new float4(b, 0f, 1f)).xy);
                    var pc = view.ToPixel(math.mul(matrix, new float4(c, 0f, 1f)).xy);
                    raster.FillTriangle(pa.x, pa.y, pb.x, pb.y, pc.x, pc.y, color);
                    seen |= InView(pa, pb, pc, raster);
                }

                if (seen) image.Shapes++;
            }

            foreach (var shapeIndex in _order)
            {
                var index = ids.ShapeIndex2Index[shapeIndex];
                var colliderId = shapes.ColliderIds[shapeIndex];
                if (!colliderId.IsEnabled() || !instances.GlobalActiveMasks[index]) continue;
                if (!composite.TryGetSlice(colliderId, out var slice)) continue;

                var transform = instances.GlobalTransforms[index];
                var seen = false;
                foreach (var (a, b) in Outline(colliderId, slice))
                {
                    var edge = transform.LocalToGlobal(new TriangleShapeState { point1 = a, point2 = b, point3 = b });
                    var pa = view.ToPixel(edge.point1);
                    var pb = view.ToPixel(edge.point2);
                    raster.DrawLine(pa.x, pa.y, pb.x, pb.y, AgentRules.HazardColor);
                    seen |= InView(pa, pb, pb, raster);
                }

                if (seen) image.Colliders++;
            }

            Span<float2> camera = stackalloc float2[4];
            AgentVisionMath.Corners(instances.CameraTransform, camera);
            for (var i = 0; i < 4; i++)
            {
                var from = view.ToPixel(camera[i]);
                var to = view.ToPixel(camera[(i + 1) % 4]);
                raster.DrawLine(from.x, from.y, to.x, to.y, AgentRules.CameraColor);
            }

            if (labels) DrawLabels(image, ref built, background);
            return image;
        }

        /// <summary> Counts <paramref name="frame"/>: active objects, visible shapes, live colliders, and the
        /// share of the camera rect the colliders cover. </summary>
        public FrameSample Measure(int frame)
        {
            _probe.Build(frame);

            ref var built = ref _probe.Frame;
            ref var ids = ref built.FrameIds;
            ref var instances = ref built.FrameInstances;
            ref var shapes = ref built.FrameShapeInstances;
            var composite = _gameData.LevelState.CompositeShapes.CompositeShapes;
            var camera = instances.CameraTransform;

            var sample = new FrameSample { Frame = frame };
            for (var index = FrameIndex.Reserved; index < ids.InstanceCount; index++)
                if (IsLevelObject(ids.Ids[index]) && instances.GlobalActiveMasks[index])
                    sample.Active++;

            _coverage ??= new Raster(AgentRules.CoverageWidth, AgentRules.CoverageHeight);
            _coverage.Clear(default);

            CollectShapes(ref built);
            foreach (var shapeIndex in _order)
            {
                if (shapes.ShapeVisibles[shapeIndex]) sample.Shapes++;

                var index = ids.ShapeIndex2Index[shapeIndex];
                var colliderId = shapes.ColliderIds[shapeIndex];
                if (!colliderId.IsEnabled() || !instances.GlobalActiveMasks[index]) continue;

                sample.Colliders++;
                if (!composite.TryGetSlice(colliderId, out var slice)) continue;

                var transform = instances.GlobalTransforms[index];
                foreach (var triangle in slice)
                {
                    var global = transform.LocalToGlobal(triangle);
                    var a = AgentVisionMath.ToCameraGrid(camera, global.point1, _coverage.Width, _coverage.Height);
                    var b = AgentVisionMath.ToCameraGrid(camera, global.point2, _coverage.Width, _coverage.Height);
                    var c = AgentVisionMath.ToCameraGrid(camera, global.point3, _coverage.Width, _coverage.Height);
                    _coverage.FillTriangle(a.x, a.y, b.x, b.y, c.x, c.y, Covered);
                }
            }

            var cells = _coverage.Width * _coverage.Height;
            sample.HazardPercent = _coverage.CountPixels(Covered) * 100f / cells;
            return sample;
        }

        /// <summary> The unit-space triangles of a shape id, or of its unit quad when there are none.
        /// </summary>
        public static List<(float2, float2, float2)> TrianglesOf(
            NativeListedHashMap<ShapeId, TriangleShapeState> composite, ShapeId shapeId)
        {
            var list = new List<(float2, float2, float2)>();
            if (shapeId.IsEnabled() && composite.TryGetSlice(shapeId, out var slice))
                foreach (var triangle in slice)
                    list.Add((triangle.point1, triangle.point2, triangle.point3));

            if (list.Count == 0) list.AddRange(UnitQuad);
            return list;
        }

        // Every live slot of BOTH pools (FrameIds.ShapeSpace), level objects only, back to front.
        private void CollectShapes(ref LevelFrameState built)
        {
            _order.Clear();
            var space = built.FrameIds.ShapeSpace;
            var map = built.FrameIds.ShapeIndex2Index;
            var objectIds = built.FrameIds.Ids;
            var transforms = built.FrameInstances.GlobalTransforms;

            for (var shapeIndex = 0; shapeIndex < space.ScheduleCount; shapeIndex++)
            {
                if (!space.IsLive(shapeIndex)) continue;
                var index = map[shapeIndex];
                if (index == FrameIndex.Invalid || !IsLevelObject(objectIds[index])) continue;
                _order.Add(shapeIndex);
            }

            _order.Sort((x, y) => AgentVisionMath.FartherFirst(Depth(x), Depth(y)));

            float Depth(int shapeIndex)
                => transforms[map[shapeIndex]].layer
                   + BuildInstancesParentingJob.GetLayerZOffset(objectIds[map[shapeIndex]]);
        }

        private List<(float2, float2, float2)> MeshTriangles(
            NativeListedHashMap<ShapeId, TriangleShapeState> composite, int meshId, ShapeId colliderId)
        {
            _triangles.Clear();
            if (_registries.ShapeMeshes.TryGetShapeId(meshId, out var shapeId)
                && composite.TryGetSlice(shapeId, out var slice))
            {
                foreach (var triangle in slice) _triangles.Add((triangle.point1, triangle.point2, triangle.point3));
                return _triangles;
            }

            _triangles.AddRange(TrianglesOf(composite, colliderId));
            return _triangles;
        }

        private List<(float2 A, float2 B)> Outline(ShapeId colliderId, NativeSlice<TriangleShapeState> slice)
        {
            if (_outlines.TryGetValue(colliderId, out var outline)) return outline;

            var triangles = new List<(float2 A, float2 B, float2 C)>(slice.Length);
            foreach (var triangle in slice) triangles.Add((triangle.point1, triangle.point2, triangle.point3));

            outline = AgentVisionMath.BoundaryEdges(triangles);
            _outlines[colliderId] = outline;
            return outline;
        }

        private void DrawLabels(SchematicImage image, ref LevelFrameState built, Pixel background)
        {
            var raster = image.Raster;
            var text = AgentVisionMath.Contrast(background);
            var shadow = text.r == 0 ? new Pixel(255, 255, 255, 160) : new Pixel(0, 0, 0, 160);
            var height = PixelFont.MeasureHeight();
            _placedLabels.Clear();

            foreach (var shapeIndex in _order)
            {
                // An inactive object is neither drawn nor hit, so an id over empty space would mislead.
                var index = built.FrameIds.ShapeIndex2Index[shapeIndex];
                if (!built.FrameInstances.GlobalActiveMasks[index]) continue;

                var centre = image.View.ToPixel(built.FrameInstances.GlobalTransforms[index].GetCenterPoint());
                if (centre.x < 0f || centre.y < 0f || centre.x >= raster.Width || centre.y >= raster.Height) continue;

                if (image.Labels >= AgentRules.MaxSchematicLabels)
                {
                    image.LabelsSkipped++;
                    continue;
                }

                // Two labels drawn over each other read as one wrong id; a label with no free row is
                // counted as not drawn, so the legend says so.
                var label = "#" + built.FrameIds.Ids[index].value;
                var width = PixelFont.MeasureWidth(label);
                var at = new int2((int)centre.x - width / 2, (int)centre.y - height / 2);
                if (!AgentVisionMath.TryPlaceLabel(_placedLabels, at, new int2(width + 1, height + 1), raster.Height,
                        LabelRowTries, out var position))
                {
                    image.LabelsSkipped++;
                    continue;
                }

                PixelFont.Draw(raster, label, position.x + 1, position.y + 1, shadow);
                PixelFont.Draw(raster, label, position.x, position.y, text);
                image.Labels++;
            }
        }

        private static bool IsLevelObject(ObjectId id) => id != ObjectId.Null && !id.IsInframe();

        // Whether a triangle's pixel box touches the image: what the legend counts is what the region shows.
        private static bool InView(float2 a, float2 b, float2 c, Raster raster)
        {
            var min = math.min(a, math.min(b, c));
            var max = math.max(a, math.max(b, c));
            return max.x >= 0f && max.y >= 0f && min.x < raster.Width && min.y < raster.Height;
        }
    }
}