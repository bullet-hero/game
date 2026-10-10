using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.SDK.Utils;

namespace BH.GameEditor.Base
{
    // Keeps LevelMeta.ResourcesMeta in step with the resource dictionaries: a record is created at import
    // (the only moment its content hash can be taken). Removal deletes it too; Undo restores it at its INDEX.
    // Docs/Architecture/LEVEL_OPERATIONS.md

    /// <summary> Creating, updating and dropping a resource's licensing record alongside it. </summary>
    public static class ResourceMetaSync
    {
        /// <summary> The record describing one resource of the level, if it has one. </summary>
        public static bool TryFind(LevelMeta meta, ResourceType resourceType, TypedResourceId resourceId,
            out ResourceMeta record)
        {
            record = null;
            if (meta?.ResourcesMeta == null) return false;

            foreach (var candidate in meta.ResourcesMeta)
            {
                if (candidate == null) continue;
                if (candidate.ResourceType != resourceType) continue;
                if (candidate.ResourceId != resourceId) continue;

                record = candidate;
                return true;
            }

            return false;
        }

        /// <summary> The record describing the level's cover, if it has one - addressed by its type
        /// alone, since a level has exactly one cover. </summary>
        public static bool TryFindLogo(LevelMeta meta, out ResourceMeta record)
            => TryFind(meta, ResourceType.LevelLogo, TypedResourceId.Null, out record);

        // PURE LIST BUILDERS, for OpMetaResourcesMeta's whole-list swap: every record is copied, so the
        // list handed to the operation shares no instance with the live one it will replace, and the
        // matched record keeps its INDEX - list order is what featured resolution reads.

        /// <summary> A copy of the level's records with the one describing (type, id) replaced by
        /// <paramref name="committed"/>, or with it appended when there was none. </summary>
        public static List<ResourceMeta> WithReplaced(LevelMeta meta, ResourceType resourceType,
            TypedResourceId resourceId, ResourceMeta committed)
        {
            var records = new List<ResourceMeta>();
            var replaced = false;

            if (meta?.ResourcesMeta != null)
            {
                foreach (var record in meta.ResourcesMeta)
                {
                    if (record == null) continue;
                    if (!replaced && record.ResourceType == resourceType && record.ResourceId == resourceId)
                    {
                        records.Add(committed);
                        replaced = true;
                        continue;
                    }

                    records.Add(record.Copy());
                }
            }

            if (!replaced) records.Add(committed);
            return records;
        }

        /// <summary> A copy of the level's records without the one describing (type, id). </summary>
        public static List<ResourceMeta> WithRemoved(LevelMeta meta, ResourceType resourceType,
            TypedResourceId resourceId)
        {
            var records = new List<ResourceMeta>();
            if (meta?.ResourcesMeta == null) return records;

            foreach (var record in meta.ResourcesMeta)
            {
                if (record == null) continue;
                if (record.ResourceType == resourceType && record.ResourceId == resourceId) continue;
                records.Add(record.Copy());
            }

            return records;
        }

        /// <summary> The record for one resource, created empty if there is none. `created` reports
        /// which of the two happened, so an Undo can remove exactly what it added and leave a record
        /// the author already owned alone. </summary>
        public static ResourceMeta Ensure(LevelMeta meta, ResourceType resourceType,
            TypedResourceId resourceId, out bool created)
        {
            created = false;
            if (meta == null) return null;

            meta.ResourcesMeta ??= new List<ResourceMeta>();
            if (TryFind(meta, resourceType, resourceId, out var record)) return record;

            if (meta.ResourcesMeta.Count >= LevelRules.MaxResourcesMeta) return null;

            record = new ResourceMeta
            {
                ResourceType = resourceType,
                ResourceId = resourceId,
            };
            meta.ResourcesMeta.Add(record);
            created = true;
            return record;
        }

        /// <summary> Record a digest against a resource. False when there was nothing to add - a
        /// malformed value, a duplicate, or a record already at its cap. </summary>
        public static bool AddHash(ResourceMeta record, string hash)
        {
            if (record == null) return false;
            if (!ContentHashUtils.IsSha256(hash)) return false;
            if (record.ResourceHashes.Count >= ResourceRules.MaxHashes) return false;

            foreach (var existing in record.ResourceHashes)
            {
                if (ContentHashUtils.Matches(existing, hash)) return false;
            }

            record.ResourceHashes.Add(hash);
            return true;
        }

        /// <summary> Undo of AddHash - drops one digest, leaving every other one in place. </summary>
        public static void RemoveHash(ResourceMeta record, string hash)
        {
            if (record == null || string.IsNullOrEmpty(hash)) return;

            for (var i = record.ResourceHashes.Count - 1; i >= 0; i--)
            {
                if (!ContentHashUtils.Matches(record.ResourceHashes[i], hash)) continue;
                record.ResourceHashes.RemoveAt(i);
                return;
            }
        }

        /// <summary> Undo of Ensure - drops a record this import created. Never call it for a record
        /// that existed beforehand; that is what Ensure's `created` flag is for. </summary>
        public static void Remove(LevelMeta meta, ResourceType resourceType, TypedResourceId resourceId)
            => TryRemove(meta, resourceType, resourceId, out _, out _);

        /// <summary> Drops the record describing one resource and reports what was dropped and from
        /// WHERE. Both outputs are what a delete has to cache to be undoable: the record carries
        /// licensing nothing else can reconstruct, and the index is what puts it back in the order
        /// <see cref="ResourceMeta.ResourceFeatured"/> is resolved in. </summary>
        public static bool TryRemove(LevelMeta meta, ResourceType resourceType,
            TypedResourceId resourceId, out ResourceMeta record, out int index)
        {
            record = null;
            index = -1;
            if (meta?.ResourcesMeta == null) return false;

            for (var i = meta.ResourcesMeta.Count - 1; i >= 0; i--)
            {
                var candidate = meta.ResourcesMeta[i];
                if (candidate == null) continue;
                if (candidate.ResourceType != resourceType) continue;
                if (candidate.ResourceId != resourceId) continue;

                record = candidate;
                index = i;
                meta.ResourcesMeta.RemoveAt(i);
                return true;
            }

            return false;
        }

        // The index is CLAMPED, not trusted: an undo may run against a list changed since (grouped deletes,
        // later edits); a near position beats a throw.

        /// <summary> Undo of <see cref="TryRemove"/> - puts a dropped record back at its index. </summary>
        public static void Insert(LevelMeta meta, int index, ResourceMeta record)
        {
            if (meta == null || record == null || index < 0) return;

            meta.ResourcesMeta ??= new List<ResourceMeta>();
            if (index > meta.ResourcesMeta.Count) index = meta.ResourcesMeta.Count;

            meta.ResourcesMeta.Insert(index, record);
        }
    }
}