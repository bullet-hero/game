using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;

namespace BH.GameEditor.Operations
{
    public class OpMetaLevelAiGenerated : UpdateValueOperation<AiGeneration>
    {
        public override string OperationNameKey => "op_meta_level-ai-generated";

        public override bool ActiveMeta => true;
        protected override AiGeneration GetValue(LevelMeta meta) => meta.LevelAiGenerated;
        protected override void SetValue(LevelMeta meta, AiGeneration value) => meta.LevelAiGenerated = value;
    }
}
