using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Values;

namespace BH.GameEditor.Operations
{
    public class OpMetaLevelName : UpdateValueOperation<IString>
    {
        public override string OperationNameKey => "op_meta_level-name";
        
        public override bool ActiveMeta => true;
        protected override IString GetValue(LevelMeta meta) => meta.LevelName.Copy();
        protected override void SetValue(LevelMeta meta, IString value) => meta.LevelName = value.Copy();
    }
}