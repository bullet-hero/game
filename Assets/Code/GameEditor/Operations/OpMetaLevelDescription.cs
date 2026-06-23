using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Values;

namespace BH.GameEditor.Operations
{
    public class OpMetaLevelDescription : UpdateValueOperation<IString>
    {
        public override string OperationNameKey => "op_meta_level-description";
        
        public override bool ActiveMeta => true;
        protected override IString GetValue(LevelMeta meta) => meta.LevelDescription.Copy();
        protected override void SetValue(LevelMeta meta, IString value) => meta.LevelDescription = value.Copy();
    }
}