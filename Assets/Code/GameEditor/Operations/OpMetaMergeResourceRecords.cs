using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Meta;
using BH.SDK.Utils;

namespace BH.GameEditor.Operations
{
    // The credits half of an import: a record for the same resource (family and id, maybe just created empty
    // by ResourceMetaSync.Ensure in the same group) is replaced, others appended. Undo keeps the whole list.

    /// <summary> Adds or replaces resource credit records, as one step. </summary>
    public class OpMetaMergeResourceRecords : LevelEditorOperation
    {
        public override string OperationNameKey => "op_meta_merge-resource-records";

        private List<ResourceMeta> _records;
        private List<ResourceMeta> _before;

        public void Init(List<ResourceMeta> records) => _records = records;

        public override void Reset()
        {
            _records = null;
            _before = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _before = meta.ResourcesMeta.CopyList();

            foreach (var record in _records)
            {
                var reference = ResourceRef.Of(record.ResourceType, record.ResourceId.value, record.ResourceGuid);
                meta.ResourcesMeta.RemoveAll(existing => existing != null
                    && ResourceRef.Of(existing.ResourceType, existing.ResourceId.value, existing.ResourceGuid) == reference);
                meta.ResourcesMeta.Add(record.Copy());
            }
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            meta.ResourcesMeta = _before.CopyList();
        }
    }
}
