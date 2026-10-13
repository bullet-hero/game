using System;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.GamePlayer.Jobs;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> What kind of thing an object draws as, for <c>object.explain</c>. </summary>
    public enum ExplainKind
    {
        /// <summary> A rect object or a prefab placement: a group, nothing of its own on screen. </summary>
        Group,

        /// <summary> A shape: fill and collider. </summary>
        Shape,

        /// <summary> A text. </summary>
        Text,

        /// <summary> An effect. </summary>
        Effect,

        /// <summary> Anything else that draws. </summary>
        Other,
    }

    /// <summary> Everything <c>object.explain</c> decides from, gathered once. Spans are half-open. </summary>
    public struct ExplainFacts
    {
        public int Id;
        public int Frame;
        public ExplainKind Kind;

        public int SpanStart;
        public int SpanEnd;

        /// <summary> False when no frame of it survives its ancestors' spans. </summary>
        public bool Resolves;

        public int ResolvedStart;
        public int ResolvedEnd;

        /// <summary> Its parent reference is set. </summary>
        public bool HasParent;

        public int ParentId;

        /// <summary> The parent is in the built frame (or, when the object is not, exists at all). </summary>
        public bool ParentPresent;

        /// <summary> The built frame holds the object. </summary>
        public bool InFrame;

        /// <summary> The built frame dropped objects even after growing. </summary>
        public bool FrameOverflowed;

        /// <summary> It is in the frame but its pool had no slot left for it. </summary>
        public bool DroppedFromPool;

        public bool ZeroSize;
        public bool Active;

        /// <summary> A shape whose mesh id is empty. </summary>
        public bool NoMesh;

        /// <summary> An effect object whose effect id names no effect, its own or a game preset. </summary>
        public bool NoEffect;

        /// <summary> Every corner alpha is zero; checked only where the colour is known. </summary>
        public bool Transparent;

        public bool OnCamera;

        /// <summary> An opaque shape drawn in front that fills a rect holding all of this one; 0 for none.
        /// </summary>
        public int CoveredBy;

        /// <summary> That shape's effective layer. </summary>
        public int CoverLayer;
    }

    /// <summary> The answer to <c>object.explain</c>: a reason and its sentence. </summary>
    public readonly struct ExplainVerdict
    {
        public readonly string Reason;
        public readonly string Detail;

        public ExplainVerdict(string reason, string detail)
        {
            Reason = reason;
            Detail = detail;
        }
    }

    /// <summary> The first reason that applies, in the fixed order of <see cref="AgentExplainReason"/>;
    /// pure, so each reason is tested on its own. </summary>
    public static class AgentExplainRules
    {
        public static ExplainVerdict Decide(in ExplainFacts f)
        {
            var self = $"#{f.Id}";

            if (f.Frame < f.SpanStart || f.Frame >= f.SpanEnd)
                return new ExplainVerdict(AgentExplainReason.OutsideSpan,
                    $"{self} plays on frames {f.SpanStart}-{f.SpanEnd - 1}; frame {f.Frame} is outside.");

            if (!f.Resolves)
                return new ExplainVerdict(AgentExplainReason.ResolvedAway,
                    $"{self} never plays: an ancestor's span leaves none of frames {f.SpanStart}-{f.SpanEnd - 1}.");

            if (f.Frame < f.ResolvedStart || f.Frame >= f.ResolvedEnd)
                return new ExplainVerdict(AgentExplainReason.ResolvedAway,
                    $"{self}'s ancestors clip it to frames {f.ResolvedStart}-{f.ResolvedEnd - 1}; frame {f.Frame} " +
                    "is cut away.");

            if (f.HasParent && !f.ParentPresent)
                return new ExplainVerdict(AgentExplainReason.Orphan,
                    $"{self}'s parent #{f.ParentId} is missing from frame {f.Frame}; a child without its parent " +
                    "is not drawn.");

            if (!f.InFrame)
                return f.FrameOverflowed
                    ? new ExplainVerdict(AgentExplainReason.CapacityOverflow,
                        $"frame {f.Frame} holds more objects than this device allows; {self} was dropped.")
                    : new ExplainVerdict(AgentExplainReason.NotInFrame,
                        $"{self} plays at frame {f.Frame}, yet the built frame does not hold it.");

            if (f.Kind == ExplainKind.Group)
                return new ExplainVerdict(AgentExplainReason.NotDrawable,
                    $"{self} is a group (a rect object or a prefab placement): it draws nothing itself; " +
                    "its children may.");

            if (f.ZeroSize)
                return new ExplainVerdict(AgentExplainReason.ZeroSize,
                    $"{self} has a zero width or height at frame {f.Frame} (an object with no size key has none).");

            if (!f.Active)
                return new ExplainVerdict(AgentExplainReason.Inactive,
                    $"{self} or one of its ancestors is inactive.");

            if (f.NoMesh)
                return new ExplainVerdict(AgentExplainReason.NoMesh,
                    $"{self} has no mesh: it is a hitbox only.");

            if (f.NoEffect)
                return new ExplainVerdict(AgentExplainReason.NoEffect,
                    $"{self} plays no effect: its effect id names none (edit_batch effect sets one).");

            if (f.Transparent)
                return new ExplainVerdict(AgentExplainReason.Transparent,
                    $"every corner of {self}'s colour has alpha 0 at frame {f.Frame}.");

            if (!f.OnCamera)
                return new ExplainVerdict(AgentExplainReason.OffCamera,
                    $"{self} lies wholly outside the camera rect at frame {f.Frame}.");

            if (f.DroppedFromPool)
                return new ExplainVerdict(AgentExplainReason.CapacityOverflow,
                    $"frame {f.Frame} holds more {KindName(f.Kind)}s than this device allows; {self} was dropped.");

            if (f.CoveredBy != 0)
                return new ExplainVerdict(AgentExplainReason.Covered,
                    $"{self} is drawn at frame {f.Frame}, but #{f.CoveredBy} (layer {f.CoverLayer}, opaque) draws " +
                    "over the whole of it: put it on a higher layer to see it.");
            return new ExplainVerdict(AgentExplainReason.Drawn, $"{self} is drawn at frame {f.Frame}.");
        }

        private static string KindName(ExplainKind kind) => kind switch
        {
            ExplainKind.Shape => "shape",
            ExplainKind.Text => "text",
            ExplainKind.Effect => "effect",
            _ => "object",
        };
    }

    /// <summary> Gathers <see cref="ExplainFacts"/> from the level and a probed frame. </summary>
    public sealed class ExplainService
    {
        private readonly AgentFrameProbe _probe;

        public ExplainService(AgentFrameProbe probe) => _probe = probe;

        /// <summary> The facts about <paramref name="obj"/> at <paramref name="frame"/>;
        /// <paramref name="fillsRect"/> says which shapes cover their whole rect (no cover is looked for
        /// without it). </summary>
        public ExplainFacts Gather(IObjectScope scope, RectObject obj, int frame, Func<ShapeId, bool> fillsRect = null)
        {
            var facts = new ExplainFacts
            {
                Id = obj.ObjectId.value,
                Frame = frame,
                Kind = KindOf(obj),
                SpanStart = obj.Span.StartFrame,
                SpanEnd = obj.Span.EndFrame,
                HasParent = obj.ParentObjectId.IsNotNull(),
                ParentId = obj.ParentObjectId.value,
            };

            facts.Resolves = FrameSpanFitMath.TryResolve(scope, obj.ObjectId, out var resolved);
            facts.ResolvedStart = resolved.StartFrame;
            facts.ResolvedEnd = resolved.EndFrame;

            _probe.Build(frame);
            ref var built = ref _probe.Frame;
            ref var ids = ref built.FrameIds;
            facts.FrameOverflowed = _probe.Overflowed;
            facts.InFrame = ids.Id2Index.TryGetValue(obj.ObjectId, out var index);

            if (!facts.InFrame)
            {
                facts.ParentPresent = !facts.HasParent || ids.Id2Index.ContainsKey(obj.ParentObjectId)
                                                       || scope.Objects.ContainsKey(obj.ParentObjectId);
                return facts;
            }

            facts.ParentPresent = !facts.HasParent || ids.ParentFrameIndexes[index] != FrameIndex.Invalid;

            ref var instances = ref built.FrameInstances;
            var transform = instances.GlobalTransforms[index];
            facts.Active = instances.GlobalActiveMasks[index];

            var size = math.abs(transform.FullSize);
            facts.ZeroSize = facts.Kind == ExplainKind.Shape && (size.x < 1e-6f || size.y < 1e-6f);

            Span<float2> corners = stackalloc float2[4];
            AgentVisionMath.Corners(transform, corners);
            AgentVisionMath.Bounds(corners, out var min, out var max);
            AgentVisionMath.Corners(instances.CameraTransform, corners);
            AgentVisionMath.Bounds(corners, out var cameraMin, out var cameraMax);
            facts.OnCamera = AgentVisionMath.Overlaps(min, max, cameraMin, cameraMax);
            if (fillsRect != null && facts.Kind is ExplainKind.Shape or ExplainKind.Text)
            {
                AgentVisionMath.Corners(transform, corners);
                var depth = transform.layer + BuildInstancesParentingJob.GetLayerZOffset(obj.ObjectId);
                FindCover(scope, ref built, index, depth, corners, fillsRect, ref facts);
            }

            switch (facts.Kind)
            {
                case ExplainKind.Shape:
                    var shapeIndex = ids.Index2ShapeIndex[index];
                    facts.DroppedFromPool = shapeIndex == FrameIndex.Invalid;
                    if (facts.DroppedFromPool) break;

                    ref var shapes = ref built.FrameShapeInstances;
                    facts.NoMesh = shapes.MeshIds[shapeIndex] == 0;
                    var colors = shapes.ShapeColorMatrices[shapeIndex];
                    facts.Transparent = colors.c0.w <= 0f && colors.c1.w <= 0f && colors.c2.w <= 0f
                                        && colors.c3.w <= 0f;
                    break;
                case ExplainKind.Text:
                    facts.DroppedFromPool = ids.Index2TextIndex[index] == FrameIndex.Invalid;
                    break;
                case ExplainKind.Effect:
                    facts.DroppedFromPool = ids.Index2EffectIndex[index] == FrameIndex.Invalid;
                    facts.NoEffect = !_probe.HasEffect(((EffectObject)obj).EffectId);
                    break;
            }

            return facts;
        }

        /// <summary> Whether a shape covers its whole rect: the catalog Square, or a level shape whose four
        /// corners are its box's. </summary>
        public static bool FillsRect(Level level, ShapeId id)
        {
            if (id == ShapeId.Square.Fill) return true;
            if (level == null || !level.Resources.CompositeShapes.TryGetValue(id, out var shape)
                || shape.Vertices.Count != 4) return false;

            foreach (var vertex in shape.Vertices)
                if (math.abs(math.abs(vertex.X) - 0.5f) > 1e-3f || math.abs(math.abs(vertex.Y) - 0.5f) > 1e-3f)
                    return false;
            return true;
        }

        // A frame's layer is a depth (the layer times ValueRules.LayerCoefficient, plus the tie-break): nearer
        // is smaller. Same order as SchematicRenderer.
        private static void FindCover(IObjectScope scope, ref LevelFrameState built, int self, float depth,
            Span<float2> mine, Func<ShapeId, bool> fillsRect, ref ExplainFacts facts)
        {
            ref var ids = ref built.FrameIds;
            ref var instances = ref built.FrameInstances;
            ref var shapes = ref built.FrameShapeInstances;
            Span<float2> theirs = stackalloc float2[4];
            for (var pass = 0; pass < 2; pass++)
            {
                var first = pass == 0 ? 0 : ids.ShapeTransparentBase;
                var count = pass == 0 ? ids.ShapeOpaqueCount : ids.ShapeTransparentCount;
                for (var s = first; s < first + count; s++)
                {
                    var other = ids.ShapeIndex2Index[s];
                    if (other == self || other == FrameIndex.Invalid || !shapes.ShapeVisibles[s]) continue;

                    var id = ids.Ids[other];
                    var transform = instances.GlobalTransforms[other];
                    var inFront = transform.layer + BuildInstancesParentingJob.GetLayerZOffset(id) < depth;
                    var colors = shapes.ShapeColorMatrices[s];
                    if (!inFront || colors.c0.w < 0.999f || colors.c1.w < 0.999f || colors.c2.w < 0.999f
                        || colors.c3.w < 0.999f) continue;
                    if (!scope.Objects.TryGetValue(id, out var cover) || cover is not ShapeObject shape
                        || !fillsRect(shape.ShapeId)) continue;

                    AgentVisionMath.Corners(transform, theirs);
                    if (!AgentVisionMath.Holds(theirs, mine)) continue;

                    facts.CoveredBy = id.value;
                    facts.CoverLayer = (int)math.round(transform.layer / ValueRules.LayerCoefficient);
                    return;
                }
            }
        }

        private static ExplainKind KindOf(RectObject obj) => obj switch
        {
            ShapeObject => ExplainKind.Shape,
            TextObject => ExplainKind.Text,
            EffectObject => ExplainKind.Effect,
            PrefabObject => ExplainKind.Group,
            _ when obj.GetType() == typeof(RectObject) => ExplainKind.Group,
            _ => ExplainKind.Other,
        };
    }
}