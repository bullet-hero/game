using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.SDK.Rules;

namespace BH.Core.Utils
{
    // Containment half of the frame standard (root CLAUDE.md, "Frames, spans and the timeline"): a child
    // lies inside its PARENT OBJECT's span, a root is not bounded by the level. Nothing is stored back:
    // Frame2Id takes the RESOLVED span, RectInstance.startFrame stays AUTHORED (keyframes are local to it).

    /// <summary> Fitting a child's FrameSpan into its parent's, honouring the child's anchors. </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class FrameSpanFitMath
    {
        /// <summary>
        /// The child span this parent allows: an anchored edge sits exactly on the parent's matching
        /// edge, an unanchored one is clamped inside. Always returns a span with FrameDuration >= 1.
        /// </summary>
        public static FrameSpan Fit(in FrameSpan child, in FrameSpan parent)
        {
            var start = child.IsAnchoredStart
                ? parent.StartFrame
                : Clamp(child.StartFrame, parent.StartFrame, parent.LastFrame);

            var end = child.IsAnchoredEnd
                ? parent.EndFrame
                : Clamp(child.EndFrame, start + FrameRules.MinFrameDuration, parent.EndFrame);

            // An anchored start can overrun an unanchored end (the parent moved right past it), in
            // which case the anchor wins and the object keeps the minimum lifetime it is entitled to.
            if (end <= start) end = start + FrameRules.MinFrameDuration;

            return FrameSpan.FromBounds(start, end, child.Anchors);
        }

        // An ANCHORED edge shows the parent's edge (nothing re-snaps the stored one); an unanchored overhang
        // shows what was typed. One answer for the inspector's span block and the Local timeline's length,
        // which disagreed while each had its own copy.

        /// <summary> The span as an editor shows it: an anchored edge follows <paramref name="parent"/>,
        /// an unanchored one stays exactly as authored. </summary>
        public static FrameSpan ResolveAnchors(in FrameSpan child, in FrameSpan parent)
        {
            if (child.Anchors == FrameAnchor.None) return child;

            var fitted = Fit(child, parent);
            var start = child.IsAnchoredStart ? fitted.StartFrame : child.StartFrame;
            var end = child.IsAnchoredEnd ? fitted.EndFrame : child.EndFrame;

            return FrameSpan.FromBounds(start, end, child.Anchors);
        }

        /// <summary> Whether a child span already satisfies the containment invariant. </summary>
        public static bool IsInside(in FrameSpan child, in FrameSpan parent) => parent.Contains(child);

        // False = nothing of it plays: a clamped one-frame span (all Fit alone can express) would flicker
        // at the parent's edge. An anchored edge is exempt - it follows the parent however far it drifted.
        // Memoised, ancestor first; depth-capped because author data can be cyclic.

        /// <summary>
        /// The span an object actually plays on - its authored span clipped by every ancestor's -
        /// or false when no frame of it survives. Pass a cache to resolve a whole scope in one pass.
        /// </summary>
        public static bool TryResolve(IObjectScope scope, ObjectId objectId,
            Dictionary<ObjectId, FrameSpan> cache, out FrameSpan resolved)
        {
            resolved = default;
            if (scope?.Objects == null) return false;

            return TryResolveImpl(scope, objectId, cache, 0, out resolved);
        }

        /// <summary> TryResolve for a caller that has no scope-wide sweep to share a cache with. </summary>
        public static bool TryResolve(IObjectScope scope, ObjectId objectId, out FrameSpan resolved) =>
            TryResolve(scope, objectId, null, out resolved);

        private static bool TryResolveImpl(IObjectScope scope, ObjectId objectId,
            Dictionary<ObjectId, FrameSpan> cache, int depth, out FrameSpan resolved)
        {
            resolved = default;
            if (depth >= LevelRules.MaxObjectDepth) return false;
            if (cache != null && cache.TryGetValue(objectId, out resolved)) return true;
            if (!scope.TryGetObject(objectId, out var obj) || obj == null) return false;

            // TryGetObject, not Objects: Prefab.Root is a FIELD with a real span, so a dictionary probe
            // read "no parent" and left top-level template objects unbounded.
            var parentId = ResolveParentId(scope, objectId, obj.ParentObjectId);
            if (parentId.IsNotNull() && scope.TryGetObject(parentId, out _))
            {
                if (!TryResolveImpl(scope, parentId, cache, depth + 1, out var parentSpan))
                    return false; // a child of an object that never plays never plays either

                if (obj.Span.Anchors == FrameAnchor.None && !obj.Span.Overlaps(parentSpan))
                    return false;

                resolved = Fit(obj.Span, parentSpan);
            }
            else
            {
                // Inside a template this is the root itself only: everything else hangs off it,
                // whether it says so or leaves the reference unset.
                resolved = obj.Span;
            }

            cache?.Add(objectId, resolved);
            return true;
        }

        // An unset parent inside a TEMPLATE means Prefab.Root (the materializer treats Null and PrefabRoot
        // alike); read as a level root it escaped the template's timeline and its anchors.
        // The root itself is exempt: mapping its own parent onto PrefabRoot makes it its own parent.

        /// <summary> The parent an object is really fitted against: its own reference, or a
        /// template's root for an object inside one that names no parent. </summary>
        private static ObjectId ResolveParentId(IObjectScope scope, ObjectId objectId, ObjectId parentId)
        {
            if (parentId.IsNotNull() || objectId == ObjectId.PrefabRoot) return parentId;

            return scope is Prefab ? ObjectId.PrefabRoot : parentId;
        }

        /// <summary>
        /// The span an object is measured against: its parent object's span, or - for a root object,
        /// or one whose parent is a reserved id - the scope's own timeline.
        /// </summary>
        public static FrameSpan GetParentSpan(IObjectScope scope, ObjectId parentObjectId, int frameDuration)
        {
            // TryGetObject, not Objects (as in TryResolveImpl): a template root is not in the dictionary.
            if (scope != null && parentObjectId.IsNotNull() &&
                scope.TryGetObject(parentObjectId, out var parent))
                return parent.Span;

            return new FrameSpan(FrameRules.MinFrame, frameDuration);
        }

        /// <summary> The scope's whole timeline, i.e. the parent span of every root object. </summary>
        public static FrameSpan GetScopeSpan(int frameDuration) =>
            new(FrameRules.MinFrame, frameDuration);

        // Parents strictly before children (breadth-first, not a dictionary sweep), depth-capped like
        // every walk over cyclic author data.

        /// <summary> Every descendant of an object, parents before children. </summary>
        public static List<ObjectId> GetSubtreeTopDown(IObjectScope scope, ObjectId rootId)
        {
            var result = new List<ObjectId>();
            if (scope?.Objects == null) return result;

            // One pass for a parent -> children map, then the subtree alone. Not ObjectSubtreeUtils
            // .BuildChildrenIndex: it drops invalid parents; PrefabRoot children must be found.
            var childrenByParent = new Dictionary<ObjectId, List<ObjectId>>();
            foreach (var pair in scope.Objects)
            {
                if (pair.Value == null) continue;

                var parentId = pair.Value.ParentObjectId;
                if (!childrenByParent.TryGetValue(parentId, out var children))
                {
                    children = new List<ObjectId>();
                    childrenByParent[parentId] = children;
                }

                children.Add(pair.Key);
            }

            // Seeded with the root, so a cycle in author data ends the walk instead of listing it.
            var visited = new HashSet<ObjectId> { rootId };
            var levelStart = 0;
            var levelEnd = 0;

            // Level by level, one depth per round, capped where the runtime stops walking a chain.
            // The first round reads the root itself, every later one the slice the previous added.
            for (var depth = 0; depth < LevelRules.MaxObjectDepth; depth++)
            {
                var added = result.Count;
                if (depth == 0) AppendChildren(childrenByParent, rootId, visited, result);
                else
                    for (var i = levelStart; i < levelEnd; i++)
                        AppendChildren(childrenByParent, result[i], visited, result);

                if (result.Count == added) break;
                levelStart = added;
                levelEnd = result.Count;
            }

            return result;
        }

        private static void AppendChildren(Dictionary<ObjectId, List<ObjectId>> childrenByParent, ObjectId parentId,
            HashSet<ObjectId> visited, List<ObjectId> result)
        {
            if (!childrenByParent.TryGetValue(parentId, out var children)) return;

            for (var i = 0; i < children.Count; i++)
                if (visited.Add(children[i]))
                    result.Add(children[i]);
        }

        private static int Clamp(int value, int min, int max)
            => value < min ? min : value > max ? max : value;
    }
}