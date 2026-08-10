using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectLoop : EditEffectResourceOperation<bool>
    {
        public override string OperationNameKey => "op_level_object_effect_loop";

        public override bool ActiveLevel => true;
        protected override bool GetValue(EffectData effectData) => effectData.Core.Loop;
        protected override void SetValue(EffectData effectData, bool value) => effectData.Core.Loop = value;

        public override bool ActiveState => true;
        protected override bool GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].core.loop;
        protected override void SetValue(ref LevelState levelState, bool value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.core.loop = value;
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
