using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    // A placement's copies are not in the scope, so the content of a prefab may share lanes; the placement
    // itself takes one like any object.

    /// <summary> The batch's last step: no two objects share an effective layer while both play. Each object
    /// the batch created, layered, parented or retimed that lands on a taken lane moves up to the first free
    /// one, its subtree with it, parents before children. The runner adds it. </summary>
    public sealed class LaneStep : AgentStep
    {
        public override string Verb => "lanes";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            error = null;
            var scope = ctx.Scope;
            var candidates = Candidates(ctx, scope);
            if (candidates.Count == 0) return true;

            var spans = new Dictionary<ObjectId, FrameSpan>(scope.Objects.Count);
            var cache = new Dictionary<ObjectId, FrameSpan>(scope.Objects.Count);
            var lanes = new Dictionary<ObjectId, int>(scope.Objects.Count);
            var kids = new Dictionary<ObjectId, List<ObjectId>>();
            foreach (var pair in scope.Objects)
            {
                lanes[pair.Key] = LayerMath.GetGlobalLayer(pair.Value, scope);
                if (FrameSpanFitMath.TryResolve(scope, pair.Key, cache, out var played)) spans[pair.Key] = played;

                if (!kids.TryGetValue(pair.Value.ParentObjectId, out var list))
                    kids[pair.Value.ParentObjectId] = list = new List<ObjectId>();
                list.Add(pair.Key);
            }

            var root = scope is Prefab prefab ? prefab.Root : null;
            var pending = new HashSet<ObjectId>(candidates);
            var moved = false;
            var step = ctx.CurrentStep;
            ctx.CurrentStep = -1;

            foreach (var id in candidates)
            {
                pending.Remove(id);
                if (!spans.TryGetValue(id, out var span)) continue;

                var obj = scope.Objects[id];
                var start = lanes[id];
                var lane = start;
                var blocker = ObjectId.Null;
                var subtree = Subtree(id, kids);
                while (IsTaken(lane, span, subtree, pending, lanes, spans, root, out var by))
                {
                    if (blocker.value == ObjectId.Null.value) blocker = by;
                    lane++;
                }

                if (lane == start) continue;

                var local = obj.Layer + lane - start;
                if (local > ValueRules.MaxLayer)
                {
                    ctx.Warn($"#{id.value} stays on layer {start} beside #{blocker.value}: no free layer is left " +
                             "above it.");
                    continue;
                }

                foreach (var member in subtree) lanes[member] += lane - start;

                var operation = ctx.Pool.Get<OpLevelObjectLayer>();
                operation.Init(id, local);
                children.Add(operation);
                ctx.Touch(id);
                moved = true;
                ctx.Warn($"#{id.value} \"{obj.Name}\": layer {start} -> {lane}, because #{blocker.value} holds " +
                         $"{start} while both play; two objects never share a layer at once.");
            }

            ctx.CurrentStep = step;
            if (moved) ctx.Hint(AgentHintKey.SameLayerOrder);
            return true;
        }

        // Creations first, in id order, then what a step re-laned; parents before their children.
        private static List<ObjectId> Candidates(AgentStepContext ctx, IObjectScope scope)
        {
            var seen = new HashSet<ObjectId>();
            var list = new List<ObjectId>();
            foreach (var pair in ctx.Created)
                if (scope.Objects.ContainsKey(pair.Value) && seen.Add(pair.Value)) list.Add(pair.Value);
            foreach (var id in ctx.LaneMoved)
                if (scope.Objects.ContainsKey(id) && seen.Add(id)) list.Add(id);

            list.Sort((a, b) =>
            {
                var depth = Depth(scope, a).CompareTo(Depth(scope, b));
                return depth != 0 ? depth : a.value.CompareTo(b.value);
            });
            return list;
        }

        private static int Depth(IObjectScope scope, ObjectId id)
        {
            var depth = 0;
            while (scope.Objects.TryGetValue(id, out var obj) && depth <= LevelRules.MaxObjectDepth)
            {
                id = obj.ParentObjectId;
                depth++;
            }

            return depth;
        }

        private static HashSet<ObjectId> Subtree(ObjectId id, Dictionary<ObjectId, List<ObjectId>> kids)
        {
            var result = new HashSet<ObjectId> { id };
            var stack = new Stack<ObjectId>();
            stack.Push(id);
            while (stack.Count > 0)
            {
                if (!kids.TryGetValue(stack.Pop(), out var list)) continue;
                foreach (var child in list)
                    if (result.Add(child)) stack.Push(child);
            }

            return result;
        }

        // Its own subtree never blocks it (it moves along), nor a later candidate: of two, the later one moves.
        private static bool IsTaken(int lane, FrameSpan span, HashSet<ObjectId> subtree, HashSet<ObjectId> pending,
            Dictionary<ObjectId, int> lanes, Dictionary<ObjectId, FrameSpan> spans, RectObject root,
            out ObjectId by)
        {
            if (root != null && root.Layer == lane && Overlaps(root.Span, span))
            {
                by = root.ObjectId;
                return true;
            }

            foreach (var pair in spans)
            {
                if (subtree.Contains(pair.Key) || pending.Contains(pair.Key) || lanes[pair.Key] != lane
                    || !Overlaps(pair.Value, span)) continue;

                by = pair.Key;
                return true;
            }

            by = ObjectId.Null;
            return false;
        }

        private static bool Overlaps(FrameSpan a, FrameSpan b) =>
            a.StartFrame < b.EndFrame && b.StartFrame < a.EndFrame;
    }
}
