using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;

namespace BH.GameEditor.Operations
{
    public class OpMetaLevelContentDescriptors : UpdateValueOperation<ContentDescriptor>
    {
        public override string OperationNameKey => "op_meta_level-content-descriptors";

        public override bool ActiveMeta => true;
        protected override ContentDescriptor GetValue(LevelMeta meta) => meta.LevelContentDescriptors;
        protected override void SetValue(LevelMeta meta, ContentDescriptor value) => meta.LevelContentDescriptors = value;
    }
}
