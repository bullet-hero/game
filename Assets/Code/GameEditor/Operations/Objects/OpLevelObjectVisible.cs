using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectVisible : EditObjectOperation<bool, Object>
    {
        public override string OperationNameKey => "op_level_object_visible";
        
        // TODO
        public override bool ActiveLevel => true;
        protected override bool GetValue(Object obj) => obj.Visible;
        protected override void SetValue(Object obj, bool value) => obj.Visible = value;

        public override bool ActiveState => true;

        protected override bool GetValue(ref LevelState levelState) => levelState.Instances.Instances[ObjectId].visible;

        protected override void SetValue(ref LevelState levelState, bool value)
        {
            var instance = levelState.Instances.Instances[ObjectId];
            instance.visible = value;
            levelState.Instances.Instances[ObjectId] = instance;
        }
    }
}