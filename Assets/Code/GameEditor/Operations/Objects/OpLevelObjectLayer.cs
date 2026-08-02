using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectLayer : EditObjectOperation<int, RectObject>
    {
        public override string OperationNameKey => "op_level_object_layer";

        public override bool ActiveLevel => true;
        protected override int GetValue(RectObject obj) => obj.Layer;
        protected override void SetValue(RectObject obj, int value) => obj.Layer = value;
        protected override string ModificationPath => Names.Layer;

        public override bool ActiveState => true;
        protected override int GetValue(ref LevelState levelState)
            => (int)levelState.Instances.Layers[ObjectId];
        protected override void SetValue(ref LevelState levelState, int value)
            => levelState.Instances.Layers[ObjectId] = value;
    }
}
