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
        protected override int ModificationField => ModificationFields.Active;

        public override bool ActiveState => true;

        // READ THROUGH TryGetValue, NEVER THE INDEXER: a NativeHashMap getter throws on a missing key, and
        // this runs AFTER the model half is written, so the throw escapes Execute before AnyApplied fires and
        // views keep the old value. An entry can be missing during a stepped build or after a cancelled one.

        protected override bool GetValue(ref LevelState levelState)
            => levelState.Instances.Actives.TryGetValue(ObjectId, out var active) ? active : Value;
        protected override void SetValue(ref LevelState levelState, bool value)
        {
            if (!levelState.Instances.Actives.ContainsKey(ObjectId)) return;
            levelState.Instances.Actives[ObjectId] = value;
        }
    }
}
