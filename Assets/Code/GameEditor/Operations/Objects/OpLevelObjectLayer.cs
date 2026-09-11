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

        // READ THROUGH TryGetValue, NEVER THE INDEXER. A NativeHashMap's getter THROWS on a key it
        // does not hold, and this one runs from EditObjectOperation.Redo AFTER the model half has
        // already been written - so an object with no LevelState entry (one edited while the
        // stepped level build is still filling it, or one whose entry a cancelled build never got
        // to) does not merely fail to update the runtime: the throw escapes LevelEditor.Execute
        // before AnyApplied fires, and every view that rebuilds off that event keeps showing the
        // old value while the model and the file already carry the new one. Updating only an
        // existing entry is the same rule ShapeInstancesGroup.ResolveShader states for itself.

        protected override int GetValue(ref LevelState levelState)
            => levelState.Instances.Layers.TryGetValue(ObjectId, out var layer) ? (int)layer : Value;
        protected override void SetValue(ref LevelState levelState, int value)
        {
            if (!levelState.Instances.Layers.ContainsKey(ObjectId)) return;
            levelState.Instances.Layers[ObjectId] = value;
        }
    }
}
