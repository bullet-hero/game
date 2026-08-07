using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Values;

namespace BH.GameEditor.Operations
{
    public class OpMetaLevelLicense : UpdateValueOperation<ILicense>
    {
        public override string OperationNameKey => "op_meta_level-license";

        public override bool ActiveMeta => true;
        protected override ILicense GetValue(LevelMeta meta) => meta.LevelLicense.Copy();
        protected override void SetValue(LevelMeta meta, ILicense value) => meta.LevelLicense = value.Copy();
    }
}
