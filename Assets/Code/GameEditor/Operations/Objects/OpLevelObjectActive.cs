using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectActive : EditObjectOperation<bool, RectObject>
    {
        public override string OperationNameKey => "op_level_object_active";

        public override bool ActiveLevel => true;
        protected override bool GetValue(RectObject obj) => obj.Active;
        protected override void SetValue(RectObject obj, bool value) => obj.Active = value;
        protected override string ModificationPath => Names.Active;

        public override bool ActiveState => true;

        protected override bool GetValue(ref LevelState levelState)
            => levelState.Instances.Actives[ObjectId];
        protected override void SetValue(ref LevelState levelState, bool value)
            => levelState.Instances.Actives[ObjectId] = value;
    }
}
