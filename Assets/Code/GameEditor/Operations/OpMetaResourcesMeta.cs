using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Meta;
using BH.SDK.Utils;

namespace BH.GameEditor.Operations
{
    // One operation for add/edit/remove of any UGC resource record, because all three are the same
    // whole-list swap - see OpMetaLevelAuthors for why the list is replaced rather than patched in
    // place, and why both directions copy.

    public class OpMetaResourcesMeta : UpdateValueOperation<List<ResourceMeta>>
    {
        public override string OperationNameKey => "op_meta_resources-meta";

        public override bool ActiveMeta => true;
        protected override List<ResourceMeta> GetValue(LevelMeta meta) => meta.ResourcesMeta.CopyList();
        protected override void SetValue(LevelMeta meta, List<ResourceMeta> value) => meta.ResourcesMeta = value.CopyList();
    }
}
