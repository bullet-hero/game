using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectRender : EditObjectOperation<bool, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_render";

        public override bool ActiveLevel => true;
        protected override bool GetValue(EffectObject obj) => obj.Core.Render;
        protected override void SetValue(EffectObject obj, bool value) => obj.Core.Render = value;

        public override bool ActiveState => true;
        protected override bool GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectCoreStates[ObjectId].render;
        protected override void SetValue(ref LevelState levelState, bool value)
        {
            var state = levelState.EffectInstances.EffectCoreStates[ObjectId];
            state.render = value;
            levelState.EffectInstances.EffectCoreStates[ObjectId] = state;
        }
    }
}
