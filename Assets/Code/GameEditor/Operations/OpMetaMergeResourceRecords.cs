using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Meta;
using BH.SDK.Utils;

namespace BH.GameEditor.Operations
{
    // THE CREDITS HALF OF AN IMPORT. Records arriving with resources from a collection are merged into
    // the level's list: a record for the same resource (the same family and id - which an add
    // operation earlier in the same group may just have created empty, see ResourceMetaSync.Ensure)
    // is replaced, anything else is appended. Undo puts the list back exactly as it was, which is why
    // the whole list is kept rather than a patch - the same trade OpMetaResourcesMeta makes.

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
