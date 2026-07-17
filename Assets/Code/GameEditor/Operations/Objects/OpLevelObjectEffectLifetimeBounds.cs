using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectLifetimeBounds : EditObjectOperation<IVector2, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_lifetime_bounds";

        public override bool ActiveLevel => true;
        protected override IVector2 GetValue(EffectObject obj) => obj.Core.LifetimeBounds;
        protected override void SetValue(EffectObject obj, IVector2 value) => obj.Core.LifetimeBounds = value;

        public override bool ActiveState => true;
        protected override IVector2 GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectCoreStates[ObjectId].lifetimeBounds.ToIVector2();
        protected override void SetValue(ref LevelState levelState, IVector2 value)
        {
            var state = levelState.EffectInstances.EffectCoreStates[ObjectId];
            state.lifetimeBounds = new Vector2State(value);
            levelState.EffectInstances.EffectCoreStates[ObjectId] = state;
        }
    }
}
