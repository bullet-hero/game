using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.SDK.Rules;

namespace BH.Core.Utils
{
    // The containment half of the frame standard, and the counterpart of LayerMath/HierarchyMath:
    // where those answer "what is this object's effective layer/depth", this answers "where is this
    // object's span allowed to be, given whose child it is".
    //
    // Two rules, and they are deliberately asymmetric. A child must lie inside its PARENT OBJECT's
    // span - outside it the runtime drops the parent from the frame, and BuildInstancesParentingJob
    // then composes the child as if it were a root (see its FrameIndex.Invalid branch), so an object
    // outliving its parent teleports into local coordinates mid-animation. A ROOT object, on the
    // other hand, is NOT bounded by the level's own timeline: running past the end of the level is
    // legal, it simply never gets played.
    //
    // Nothing here is ever stored back onto an object. RectObject.Span is the AUTHORED span - what
    // the author typed - and only an explicit edit of that object writes to it; what a span actually
    // plays as is computed on read, by TryResolve, exactly like LayerMath.GetGlobalLayer computes an
    // effective layer without ever collapsing obj.Layer. That is what makes shrinking a parent
    // reversible: the child's authored 80 survives being clipped to 50, so regrowing the parent
    // brings it back on its own, with no edit and no undo entry.
    //
    // The two halves of LevelState take different sides of that split, and getting them the wrong
    // way round is silent: Frame2Id (which frames an object is VISIBLE on) takes the resolved span,
    // while RectInstance.startFrame stays AUTHORED, because keyframes are stored local to it - a
    // clipped base would slide an object's whole animation instead of just hiding its tail.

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

        // WHAT AN EDITOR SHOWS IS NOT WHAT Fit COMPUTES, and the difference is exactly one rule:
        // an ANCHORED edge is not an authored number at all - "follow the parent's edge" is what the
        // author asked for, so the parent's edge is what they must be shown, and nothing re-snaps the
        // stored one when the parent is edited afterwards. An UNANCHORED edge hanging outside its
        // parent, on the other hand, is legal authored data whose overhanging part simply never
        // plays; showing it clipped would hide what the author typed.
        //
        // Resolved on read and never written back, like everything else here. It lives beside Fit
        // rather than in a view because TWO surfaces answer it - the inspector's span block and the
        // Local timeline's own length - and they were free to disagree while each had its own copy:
        // shrinking a parent from 120 to 90 moved the inspector's number and left the timeline
        // drawing 120 frames of ruler for an object that stops at 90.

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

        // False is not an error case, it is the fifth possible answer alongside a resolved span: an
        // object whose authored span shares no frame with its parent's plays on no frame at all.
        // Returning a clamped one-frame span instead - which is what Fit alone would do, since
        // FrameDuration >= 1 leaves it no way to express "nothing" - makes such an object flicker for
        // a single frame at its parent's edge, which reads as a rendering bug rather than as content
        // the author placed outside its parent.
        //
        // An anchored edge is exempt: "follow the parent's edge" is an instruction to move, so an
        // anchored object always plays, however far its authored span has drifted from its parent's.
        //
        // Resolving is memoised rather than iterative because an ancestor must be resolved before its
        // descendant, and a caller sweeping a whole scope hits every parent before its children
        // anyway - so the cache turns what looks like a per-object walk into one pass overall. The
        // recursion is depth-capped like every other walk over author data, which can be cyclic.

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

            // RESOLVED THROUGH TryGetObject, NOT THROUGH Objects, and that one word is what makes a
            // template's root bound its children. Prefab.Root is a real object with a real span -
            // the template's whole timeline - and it is a FIELD rather than an entry in Objects, so
            // the plain dictionary probe read "parent not found" and fell into the unbounded branch
            // below: a top-level template object was fitted against nothing and an ANCHORED one
            // followed nothing, which drew a child longer than the template it lives in.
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
                // A root object is not bounded by the scope's own timeline - running past the end of
                // the level is legal, it simply never gets played. Inside a TEMPLATE this is the
                // root itself and nothing else: every other object there hangs off it, whether it
                // says so or leaves the reference unset.
                resolved = obj.Span;
            }

            cache?.Add(objectId, resolved);
            return true;
        }

        // AN UNSET PARENT IS NOT THE SAME ANSWER IN A TEMPLATE AS IT IS IN A LEVEL, and reading it
        // as one is what let a template's top-level object escape its own template. Inside a Prefab
        // everything hangs off Prefab.Root whether it says so or leaves the reference unset (the
        // materializer treats Null and ObjectId.PrefabRoot identically, see PrefabMaterializer's
        // RemapParents) - so the unbounded-root branch below, which is correct for a level, handed
        // such an object its raw authored span: an edit that moved that span (a paste lands wherever
        // the author dropped it) was then neither clipped to the template's timeline nor pulled back
        // by its own anchors, while the materialized copies - whose parent IS the placement - played
        // it fitted. The two disagreed until the author retyped the span by hand.
        //
        // THE ROOT ITSELF IS EXEMPT and the guard is not cosmetic: mapping its own unset parent onto
        // PrefabRoot makes it its own parent, and the recursion then walks to MaxObjectDepth and
        // answers false for the root - i.e. for every object in the template.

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
            // TryGetObject, not Objects, for TryResolveImpl's reason: inside a template the root
            // answers to an id and is not in the dictionary. The two agree there anyway - the root's
            // span IS the template's timeline - but disagreeing silently is exactly how the fallback
            // below stopped being a fallback.
            if (scope != null && parentObjectId.IsNotNull() &&
                scope.TryGetObject(parentObjectId, out var parent))
                return parent.Span;

            return new FrameSpan(FrameRules.MinFrame, frameDuration);
        }

        /// <summary> The scope's whole timeline, i.e. the parent span of every root object. </summary>
        public static FrameSpan GetScopeSpan(int frameDuration) =>
            new(FrameRules.MinFrame, frameDuration);

        // Parents strictly before children, so a child is always fitted against a parent that has
        // already been fitted itself - the reason this is a breadth-first walk rather than a
        // dictionary sweep. Bounded by MaxObjectDepth like every other walk over author data, which
        // can be cyclic.

        /// <summary> Every descendant of an object, parents before children. </summary>
        public static List<ObjectId> GetSubtreeTopDown(IObjectScope scope, ObjectId rootId)
        {
            var result = new List<ObjectId>();
            if (scope?.Objects == null) return result;

            // One pass for a parent -> children map, then a walk of the subtree alone: this used to
            // rescan the whole scope once per depth level with List.Contains on both sides, which
            // every move, span edit, reparent and cut paid once per object it touched. Deliberately
            // not ObjectSubtreeUtils.BuildChildrenIndex: that one drops invalid parents, and the
            // children of ObjectId.PrefabRoot are exactly what a template-rooted walk must find.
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