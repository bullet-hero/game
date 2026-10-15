using BH.GameEditor.Base;
using BH.SDK.Models;

namespace BH.GameEditor.Operations
{
    public class OpMetaLevelDifficulty : UpdateValueOperation<int>
    {
        public override string OperationNameKey => "op_meta_level-difficulty";

        public override bool ActiveMeta => true;
        protected override int GetValue(LevelMeta meta) => meta.LevelDifficulty;
        protected override void SetValue(LevelMeta meta, int value) => meta.LevelDifficulty = value;
    }
}
