using BH.GameEditor.Base;
using BH.SDK.Models.Data;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectName : EditEffectResourceOperation<string>
    {
        public override string OperationNameKey => "op_level_object_effect_name";

        public override bool ActiveLevel => true;
        protected override string GetValue(EffectData effectData) => effectData.Name;
        protected override void SetValue(EffectData effectData, string value) => effectData.Name = value;
    }
}
