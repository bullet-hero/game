using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectLoop : EditObjectOperation<bool, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_loop";

        public override bool ActiveLevel => true;
        protected override bool GetValue(EffectObject obj) => obj.Core.Loop;
        protected override void SetValue(EffectObject obj, bool value) => obj.Core.Loop = value;

        public override bool ActiveState => true;
        protected override bool GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectCoreStates[ObjectId].loop;
        protected override void SetValue(ref LevelState levelState, bool value)
        {
            var state = levelState.EffectInstances.EffectCoreStates[ObjectId];
            state.loop = value;
            levelState.EffectInstances.EffectCoreStates[ObjectId] = state;
        }
    }
}
