using System;
using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Operations.Resources;
using BH.SDK.Models.Primitives;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Utils
{
    // What one applied operation invalidates in the search index. Pure, so the rule that keeps the
    // index honest is decidable from the operation alone and pinned by tests rather than discovered
    // in the field.
    //
    // The design rule is CORRECTNESS BY DEFAULT, PRECISION BY TABLE: an operation this file does not
    // recognise falls through to a full rebuild of every content domain. That is always right and
    // merely slow, so a new OpXxx added elsewhere in the project can never silently desync the index
    // - the worst it can do is make one rebuild coarser until someone adds its row here.
    //
    // Patching exists only for the Object domain, because only it is expensive enough to matter
    // (LevelRules.MaxObjects is 262 144) and only it has a non-generic way to name what changed
    // (IObjectTargetedOperation / ICreateObjectOperation). A patch is a re-read, not a delta: the
    // caller looks the id up in the scope and either replaces the entry or drops it when the object
    // is gone. Trusting the marker to mean "the object exists" is exactly the bug this comment
    // exists to prevent - OpLevelDeleteObject implements IObjectTargetedOperation too.

    /// <summary> What an applied operation invalidated. </summary>
    public readonly struct SearchInvalidationResult
    {
        /// <summary>Domains that must be collected again from scratch.</summary>
        public readonly SearchDomainMask FullRebuild;

        /// <summary>How many object ids were appended to the caller's patch list.</summary>
        public readonly int PatchedCount;

        public SearchInvalidationResult(SearchDomainMask fullRebuild, int patchedCount)
        {
            FullRebuild = fullRebuild;
            PatchedCount = patchedCount;
        }

        public bool IsEmpty => FullRebuild == SearchDomainMask.None && PatchedCount == 0;
    }

    /// <summary> Maps an applied operation to the part of the search index it invalidated. </summary>
    public static class SearchInvalidation
    {
        // NOTHING INDEXES A KEYFRAME, so most keyframe families invalidate nothing at all. What an
        // entry carries about an object is its name, its authored span and its tags, and no keyframe
        // edit moves any of them - a domain marked dirty here would rebuild the whole object index on
        // every drag of a curve. The audio family is the exception, and only conservatively: a track's
        // own row is a name and a span, which its keyframes do not touch either, but the two audio
        // tracks sit on the LevelTrack the row is built from.

        /// <summary>
        /// What <paramref name="operation"/> invalidated. Object ids to re-read are appended to
        /// <paramref name="patchedIds"/>, which the caller owns and is expected to clear beforehand
        /// (it is reused across edits so a routine rename allocates nothing).
        /// </summary>
        public static SearchInvalidationResult Resolve(LevelEditorOperation operation, List<ObjectId> patchedIds)
        {
            if (operation == null) return new SearchInvalidationResult(SearchDomainMask.None, 0);

            var startCount = patchedIds?.Count ?? 0;
            var domains = ResolveDomains(operation, patchedIds);
            var patched = (patchedIds?.Count ?? 0) - startCount;

            return new SearchInvalidationResult(domains, patched);
        }

        private static SearchDomainMask ResolveDomains(LevelEditorOperation operation, List<ObjectId> patchedIds)
        {
            // A group carries no identity of its own - its children do, exactly as
            // LevelEditor.ResyncTargetedPlacements walks them.
            if (operation is ICompositeOperation composite)
            {
                var union = SearchDomainMask.None;
                var children = composite.Children;
                for (var i = 0; i < children.Count; i++)
                    union |= ResolveDomains(children[i], patchedIds);
                return union;
            }

            if (operation is ICreateObjectOperation created)
            {
                // A seeded prefab placement writes a whole materialized subtree into the scope, so
                // the one id it can name is not what changed - the same reason OpLevelObjectPrefabId
                // is in SubtreeWideTargeted below. An unseeded one creates exactly one object and
                // stays a patch.
                if (operation is OpLevelCreatePrefabObject { SeedsPlacement: true })
                    return SearchDomainMask.Object;

                // Null before the first Redo, and after an Undo it names an object that is gone -
                // both are handled by the patch being a re-read rather than a write.
                if (created.CreatedObjectId.IsValid())
                {
                    patchedIds?.Add(created.CreatedObjectId);
                    return SearchDomainMask.Object;
                }

                return SearchDomainMask.Object;
            }

            if (operation is IObjectTargetedOperation targeted)
            {
                // Being targeted is not the same as touching one object - see SubtreeWideTargeted.
                if (SubtreeWideTargeted.Contains(operation.GetType()))
                    return SearchDomainMask.Object;

                if (targeted.TargetObjectId.IsValid())
                {
                    patchedIds?.Add(targeted.TargetObjectId);
                    return SearchDomainMask.Object;
                }

                return SearchDomainMask.Object;
            }

            if (operation is IKeyframeOperation or IKeyframeValueOperation)
                return SearchDomainMask.None;

            if (operation is IAudioKeyframeOperation or IAudioKeyframeValueOperation)
                return SearchDomainMask.AudioTrack;

            if (operation is ILevelKeyframeOperation or ILevelKeyframeValueOperation)
                return SearchDomainMask.None;

            if (operation is IEffectResourceOperation)
                return SearchDomainMask.Effect;

            // The one family where "everything changed" is the answer rather than the fallback:
            // OpLevelFixRules and OpLevelRawEdit swap the whole aggregate, so an object, a resource
            // and a polymorphic value can all have moved in one step.
            if (operation is LevelSnapshotOperation)
                return SearchDomainMask.Content;

            if (ExplicitDomains.TryGetValue(operation.GetType(), out var resourceDomain))
                return resourceDomain;

            return SearchDomainMask.Content;
        }

        // IObjectTargetedOperation names ONE object, but four of its implementors reach a whole
        // subtree while doing so: a delete takes a placement's materialized children with it, a split
        // cuts every descendant and mints a copy of each, setting a PrefabId materializes or destroys
        // the placement's whole subtree, and removing overrides re-applies the template across every
        // materialized child (a Name override among them). Patching only the named id would leave the
        // index describing objects that no longer exist - which is precisely the desync the tests
        // hunt for, so these fall back to rebuilding the domain.
        private static readonly HashSet<Type> SubtreeWideTargeted = new()
        {
            typeof(OpLevelDeleteObject),
            typeof(OpLevelObjectSplit),
            typeof(OpLevelObjectPrefabId),
            typeof(OpLevelObjectRemoveModifications),
            typeof(OpLevelObjectClearModifications),
        };

        // An explicit type table rather than a name prefix or a shared base: the resource operations
        // have neither, and matching on "Op*ShapeResource" would silently reclassify the day someone
        // renames one. A family missing from here falls through to Content, which is coarse but
        // never wrong.
        private static readonly Dictionary<Type, SearchDomainMask> ExplicitDomains = new()
        {
            [typeof(OpLevelAddShapeResource)] = SearchDomainMask.Shape,
            [typeof(OpLevelRemoveShapeResource)] = SearchDomainMask.Shape,
            [typeof(OpLevelUpdateShapeResource)] = SearchDomainMask.Shape,

            [typeof(OpLevelAddTextureResource)] = SearchDomainMask.Texture,
            [typeof(OpLevelRemoveTextureResource)] = SearchDomainMask.Texture,

            [typeof(OpLevelAddFontResource)] = SearchDomainMask.Font,
            [typeof(OpLevelRemoveFontResource)] = SearchDomainMask.Font,

            [typeof(OpLevelAddAudioResource)] = SearchDomainMask.Audio,
            [typeof(OpLevelRemoveAudioResource)] = SearchDomainMask.Audio,

            [typeof(OpLevelAddEffectResource)] = SearchDomainMask.Effect,
            [typeof(OpLevelRemoveEffectResource)] = SearchDomainMask.Effect,
            [typeof(OpLevelUpdateEffectResource)] = SearchDomainMask.Effect,

            [typeof(OpLevelAddThemeResource)] = SearchDomainMask.Theme,
            [typeof(OpLevelRemoveThemeResource)] = SearchDomainMask.Theme,
            [typeof(OpLevelUpdateThemeResource)] = SearchDomainMask.Theme,

            // A prefab TEMPLATE change re-materializes every placement of it, so the objects those
            // placements own change with it - the object domain goes stale alongside the prefab one.
            [typeof(OpLevelAddPrefabResource)] = SearchDomainMask.Prefab | SearchDomainMask.Object,
            [typeof(OpLevelRemovePrefabResource)] = SearchDomainMask.Prefab | SearchDomainMask.Object,
            [typeof(OpLevelUpdatePrefabResource)] = SearchDomainMask.Prefab | SearchDomainMask.Object,

            // Flattening changes what objects ARE, never which templates exist - the prefab library
            // is untouched by design, so the prefab domain stays valid.
            [typeof(OpLevelObjectPrefabFlatten)] = SearchDomainMask.Object,

            // Not a resource edit, listed for the same reason: a paste has no single target (it
            // deliberately implements neither marker), so without a row it would fall through to
            // rebuilding every content domain over an edit that only ever adds objects.
            [typeof(OpLevelPasteObjects)] = SearchDomainMask.Object,
        };
    }
}