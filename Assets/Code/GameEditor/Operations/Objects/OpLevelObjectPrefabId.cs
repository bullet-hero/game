using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    // Changing a placement's PrefabId is a structural operation, not a simple value swap - the
    // referenced template's whole materialized subtree must be torn down and/or (re)created (see
    // PrefabMaterializer). Covers all three transitions symmetrically: null -> X (first
    // assignment - materialize only), X -> Y (destroy X's subtree, materialize Y's), X -> null
    // (destroy only). Not an EditObjectOperation<PrefabId, PrefabObject> because none of those
    // transitions is a plain field swap.
    public class OpLevelObjectPrefabId : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_prefab_id";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;
        
        private PrefabId _value;
        private PrefabId _cachedValue;

        public void Init(ObjectId objectId, PrefabId value)
        {
            ObjectId = objectId;
            _value = value;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _value = PrefabId.Null;
            _cachedValue = PrefabId.Null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var placement = (PrefabObject)scope.Objects[ObjectId];
            _cachedValue = placement.PrefabId;
            Apply(level, ref levelState, placement, scope, _value);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var placement = (PrefabObject)scope.Objects[ObjectId];
            Apply(level, ref levelState, placement, scope, _cachedValue);
        }

        private void Apply(Level level, ref LevelState levelState, PrefabObject placement, IObjectScope scope, PrefabId newValue)
        {
            var counter = TargetCounter ?? level.Settings;
            var syncLevelState = scope.Equals(level.Game);

            if (placement.PrefabId.IsEnabled())
                PrefabMaterializer.DestroyPlacement(placement, scope, syncLevelState, ref levelState);

            placement.PrefabId = newValue;

            if (newValue.IsEnabled())
                PrefabMaterializer.MaterializePlacement(placement, scope, counter, level, syncLevelState, ref levelState);
        }
    }
}
