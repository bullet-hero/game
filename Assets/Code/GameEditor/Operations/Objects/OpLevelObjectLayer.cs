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
        protected override int ModificationField => ModificationFields.Layer;

        public override bool ActiveState => true;

        // READ THROUGH TryGetValue, NEVER THE INDEXER: a NativeHashMap getter throws on a missing key, and
        // this runs AFTER the model half is written, so the throw escapes Execute before AnyApplied fires and
        // views keep the old value. An entry can be missing during a stepped build or after a cancelled one.

        protected override int GetValue(ref LevelState levelState)
            => levelState.Instances.Layers.TryGetValue(ObjectId, out var layer) ? (int)layer : Value;
        protected override void SetValue(ref LevelState levelState, int value)
        {
            if (!levelState.Instances.Layers.ContainsKey(ObjectId)) return;
            levelState.Instances.Layers[ObjectId] = value;
        }
    }
}
