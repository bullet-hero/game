using BH.GameEditor.Base;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations
{
    public class OpLevelCreatePrefabObject : CreateObjectOperation<PrefabObject>
    {
        public override string OperationNameKey => "op_game_create-prefab-object";

        protected override string NewObjectNamePrefix => "Prefab";

        protected override void UpdateCreatedObject(PrefabObject obj)
        {
            // Created empty (PrefabId.Null, the ctor default) - the author picks the target Prefab
            // afterward via the Inspector's PrefabSelectorView, which goes through
            // OpLevelObjectPrefabId's null -> X transition to actually materialize its content.
            obj.PrefabId = PrefabId.Null;
        }
    }
}
