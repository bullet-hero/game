using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.SDK.Utils;

namespace BH.GameEditor.Base
{
    // Keeps LevelMeta.ResourcesMeta in step with the level's own resource dictionaries when a
    // resource is imported. A record is created at import rather than left for the author to add
    // later because that is the only moment the content hash can be taken at all - the bytes are in
    // hand exactly once, and nothing downstream can recover them from a resource that later moved,
    // was re-encoded or disappeared behind a dead URL.
    //
    // The record it creates is deliberately empty apart from its identity and hash: license
    // NoSpecified, no authors, no url. That is an honest description of what is known one click
    // after a file picker, and a publish profile refuses it until the author fills it in - which is
    // the intended pressure, not an oversight.
    //
    // Removal is NOT the mirror image. Deleting a resource leaves its record in place: the record
    // holds licensing the author typed by hand, the resource may well come back (a re-import, an
    // undone delete), and an orphaned record is only ever reported as advice. Losing an hour of
    // paperwork to a misclick would be the worse failure.

    /// <summary> Creating and updating a resource's licensing record as it is imported. </summary>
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
        {
            if (meta?.ResourcesMeta == null) return;

            for (var i = meta.ResourcesMeta.Count - 1; i >= 0; i--)
            {
                var candidate = meta.ResourcesMeta[i];
                if (candidate == null) continue;
                if (candidate.ResourceType != resourceType) continue;
                if (candidate.ResourceId != resourceId) continue;

                meta.ResourcesMeta.RemoveAt(i);
                return;
            }
        }
    }
}
