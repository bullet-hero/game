using System;
using System.Collections;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.GameEditor.Agent;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Agent.Steps;

namespace BH.Services.GameEditor.Agent
{
    // Looked at once the batch has landed, over the objects it touched: a verdict on the level as it ended
    // up, which no single step can give. Nothing here fails a batch.

    /// <summary> The legal oddities a batch leaves behind, worded for the AI. </summary>
    public static class AgentBatchWarnings
    {
        private static readonly string[] RandomSuffixes =
        {
            "MinMax", "MinMaxStep", "Rect", "RectStep", "Circle", "Lerp", "LerpStep",
        };

        /// <summary> Every check over the batch's objects; without <paramref name="levelDuration"/> (frames) a
        /// level-scoped batch skips the end-of-level one. </summary>
        public static void Collect(AgentStepContext ctx, int? levelDuration = null, Level level = null)
        {
            var scope = ctx.Scope;
            if (level != null) WarnLeftShapes(ctx, level);
            WarnZeroSize(ctx, scope);
            WarnSpanOutsideParent(ctx, scope);
            WarnSpanPastEnd(ctx, scope, levelDuration);
            WarnKeysOutsideSpan(ctx, scope);
            WarnSharedRandomRolls(ctx, scope);
            WarnPlacementLayers(ctx, scope);
        }

        // Lockstep: ShapeDeleteStep.UsedShapes - a level shape outlives the last object drawing it.
        private static void WarnLeftShapes(AgentStepContext ctx, Level level)
        {
            if (ctx.LeftShapes.Count == 0) return;

            var used = ShapeDeleteStep.UsedShapes(level, new HashSet<ObjectId>(), ctx.Scope);
            var count = 0;
            var step = -1;
            foreach (var pair in ctx.LeftShapes)
            {
                if (!level.Resources.CompositeShapes.ContainsKey(pair.Key) || used.Contains(pair.Key)) continue;

                count++;
                if (step < 0) step = pair.Value;
            }

            if (count == 0) return;

            var current = ctx.CurrentStep;
            ctx.CurrentStep = step;
            ctx.Warn($"delete: {count} level shape(s) are now used by no object and stay in the level; " +
                     "shapedelete with unused: true removes them.");
            ctx.CurrentStep = current;
        }

        // A pack leaves the packed layer on its placement, so a later placement at another layer under the same
        // parent draws its copies elsewhere - often under the backdrop the first one sat above.
        private static void WarnPlacementLayers(AgentStepContext ctx, IObjectScope scope)
        {
            var warned = new HashSet<PrefabId>();
            foreach (var pair in ctx.Created)
            {
                if (!scope.Objects.TryGetValue(pair.Value, out var obj) || obj is not PrefabObject placed) continue;
                if (warned.Contains(placed.PrefabId)) continue;

                // The oldest placement of the template under that parent is the one the others follow.
                PrefabObject first = null;
                foreach (var other in scope.Objects.Values)
                {
                    if (other is not PrefabObject sibling || sibling.ObjectId == placed.ObjectId) continue;
                    if (sibling.PrefabId != placed.PrefabId || sibling.ParentObjectId != placed.ParentObjectId) continue;
                    if (first == null || sibling.ObjectId.value < first.ObjectId.value) first = sibling;
                }

                if (first == null || first.ObjectId.value > placed.ObjectId.value) continue;

                var layer = LayerMath.GetGlobalLayer(placed, scope);
                var firstLayer = LayerMath.GetGlobalLayer(first, scope);
                if (firstLayer == layer) continue;

                warned.Add(placed.PrefabId);
                ctx.Warn($"#{placed.ObjectId.value} places its template at layer {layer}, but #" +
                         $"{first.ObjectId.value} places the same one at {firstLayer} under the same parent; " +
                         "a copy draws at its placement's layer plus its own.");
            }
        }

        // A root running past the end is legal and those frames never play; a child is WarnSpanOutsideParent's.
        private static void WarnSpanPastEnd(AgentStepContext ctx, IObjectScope scope, int? levelDuration)
        {
            var duration = scope is Prefab template ? template.Root.Span.FrameDuration : levelDuration;
            if (!duration.HasValue) return;

            var name = scope is Prefab ? "template" : "level";
            var last = FrameRules.LastFrameOf(duration.Value);
            foreach (var id in ctx.Touched)
            {
                if (!scope.Objects.TryGetValue(id, out var obj) || obj.ParentObjectId.IsNotNull()) continue;
                if (scope is Prefab && id == ObjectId.PrefabRoot) continue;

                if (obj.Span.LastFrame <= last) continue;

                ctx.Warn($"#{id.value} runs to f{obj.Span.LastFrame}, past the {name}'s last frame f{last}; " +
                         "the frames after it never play.");
            }
        }

        // A key past its object's span is legal and never reached: the value holds from the last key inside.
        private static void WarnKeysOutsideSpan(AgentStepContext ctx, IObjectScope scope)
        {
            foreach (var id in ctx.Touched)
            {
                if (!scope.Objects.TryGetValue(id, out var obj)) continue;

                foreach (var name in Steps.AgentKeyTracks.Names)
                {
                    if (!Steps.AgentKeyTracks.TryParse(name, out var track)
                        || Steps.AgentKeyTracks.WhyNotOn(track, obj) != null)
                        continue;

                    var outside = new List<int>();
                    foreach (IKeyframe key in Steps.AgentKeyTracks.GetList(track, obj))
                    {
                        var global = obj.Span.ToGlobalFrame(key.Frame);
                        if (!obj.Span.Contains(global)) outside.Add(global);
                    }

                    if (outside.Count == 0) continue;

                    outside.Sort();
                    ctx.Warn($"#{id.value} {name} has {outside.Count} key(s) outside its span {obj.Span} " +
                             $"(first f{outside[0]}); they are never reached.");
                }
            }
        }

        private static void WarnZeroSize(AgentStepContext ctx, IObjectScope scope)
        {
            foreach (var pair in ctx.Created)
            {
                if (!scope.Objects.TryGetValue(pair.Value, out var obj)) continue;
                if ((obj is not ShapeObject && obj is not TextObject) || obj.Sizes.Count > 0) continue;

                ctx.Warn($"{pair.Key} (#{pair.Value.value}) has no size keyframe, so it has no extent and draws " +
                         "nothing; defaults.size is zero.");
                ctx.Hint(AgentHintKey.ZeroSizeGroup);
            }
        }

        private static void WarnSpanOutsideParent(AgentStepContext ctx, IObjectScope scope)
        {
            foreach (var id in ctx.Touched)
            {
                if (!scope.Objects.TryGetValue(id, out var obj)) continue;
                if (!scope.TryGetObject(obj.ParentObjectId, out var parent) || parent == null) continue;

                var resolved = FrameSpanFitMath.ResolveAnchors(obj.Span, parent.Span);
                if (parent.Span.Contains(resolved)) continue;

                ctx.Warn($"#{id.value} is authored as {resolved}, reaching outside its parent " +
                         $"#{parent.ObjectId.value} {parent.Span}; it only plays where they overlap.");
                ctx.Hint(AgentHintKey.SpanOutsideParent);
            }
        }

        private static void WarnSharedRandomRolls(AgentStepContext ctx, IObjectScope scope)
        {
            var told = new HashSet<(int, int)>();
            foreach (var id in ctx.Touched)
            {
                if (!scope.Objects.TryGetValue(id, out var obj) || !CarriesRandom(obj)) continue;

                var layer = LayerMath.GetGlobalLayer(obj, scope);
                foreach (var other in scope.Objects.Values)
                {
                    if (other.ObjectId == id || other.Span.StartFrame != obj.Span.StartFrame) continue;
                    if (LayerMath.GetGlobalLayer(other, scope) != layer || !CarriesRandom(other)) continue;

                    var low = Math.Min(id.value, other.ObjectId.value);
                    var high = Math.Max(id.value, other.ObjectId.value);
                    if (!told.Add((low, high))) continue;

                    ctx.Warn($"#{low} and #{high} share effective layer {layer} and start frame " +
                             $"{obj.Span.StartFrame} and carry random values, so they roll identical numbers.");
                    ctx.Hint(AgentHintKey.SameLayerSameStartRandom);
                }
            }
        }

        /// <summary> Whether any keyframe of the object holds a random value (a box, a circle or a segment).
        /// </summary>
        public static bool CarriesRandom(RectObject obj)
        {
            if (AnyRandom(obj.Positions) || AnyRandom(obj.Rotations) || AnyRandom(obj.Scales)
                || AnyRandom(obj.Sizes) || AnyRandom(obj.AnchorsMin) || AnyRandom(obj.AnchorsMax)
                || AnyRandom(obj.Pivots))
                return true;

            switch (obj)
            {
                case ShapeObject shape: return AnyRandom(shape.Colors) || AnyRandom(shape.UVs);
                case TextObject text:
                    return AnyRandom(text.Colors) || AnyRandom(text.FontSizes) || AnyRandom(text.Fillments)
                           || AnyRandom(text.Appearings);
                default: return false;
            }
        }

        private static bool AnyRandom(IList keys)
        {
            foreach (var item in keys)
                if (IsRandom(item))
                    return true;

            return false;
        }

        private static bool IsRandom(object value)
        {
            if (value == null) return false;

            var name = value.GetType().Name;
            foreach (var suffix in RandomSuffixes)
                if (name.EndsWith(suffix, StringComparison.Ordinal))
                    return true;

            if (value is not IKeyframe && !IsValueFamily(value)) return false;

            foreach (var member in AgentValueCodec.MembersOf(value.GetType()))
                if (IsRandom(member.GetValue(value)))
                    return true;

            return false;
        }

        private static bool IsValueFamily(object value)
        {
            foreach (var family in AgentValueCodec.Families)
                if (family.IsInstanceOfType(value))
                    return true;

            return false;
        }
    }
}