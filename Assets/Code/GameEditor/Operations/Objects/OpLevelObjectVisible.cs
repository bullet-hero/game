using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectVisible : EditObjectOperation<bool, RectObject>
    {
        public override string OperationNameKey => "op_level_object_visible";
        
        // TODO
        public override bool ActiveLevel => true;
        protected override bool GetValue(RectObject obj) => obj.Visible;
        protected override void SetValue(RectObject obj, bool value) => obj.Visible = value;

        public override bool ActiveState => true;

        protected override bool GetValue(ref LevelState levelState)
            => levelState.RectInstances.Visibles[ObjectId];
        protected override void SetValue(ref LevelState levelState, bool value)
            => levelState.RectInstances.Visibles[ObjectId] = value;
    }
}