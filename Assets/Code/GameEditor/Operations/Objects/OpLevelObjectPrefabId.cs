using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;

namespace BH.GameEditor.Operations.Objects
{
    // Structural, not a field swap: the template's materialized subtree is torn down and/or rebuilt (null ->
    // X materialize, X -> Y destroy then materialize, X -> null destroy), so not an EditObjectOperation.
    public class OpLevelObjectPrefabId : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_prefab_id";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private PrefabId _value;
        private PrefabId _cachedValue;
        private bool _refused;

        public override bool WasRefused => _refused;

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
            _refused = false;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var placement = (PrefabObject)scope.Objects[ObjectId];
            _cachedValue = placement.PrefabId;
            _refused = false;

            // THE ONE PLACE A PREFAB EDGE IS ADDED: existing edges were refused here if they closed a loop,
            // so one edge is the whole check. A cyclic template materializes NOTHING: refused (no-op Redo).
            // Fully qualified: the PrefabMaterializer property shadows the type. Null host = level, no loop.
            if (BH.Core.Services.PrefabMaterializer.WouldCreateCycle((scope as Prefab)?.PrefabId, _value, level))
            {
                BHLogger.LogError<OpLevelObjectPrefabId>(
                    $"Prefab {_value.value} placed under object {ObjectId.value} would make a " +
                    "template place itself - refused");
                _value = _cachedValue;
                _refused = true;
                return;
            }

            Apply(level, ref levelState, placement, scope, _value);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_refused) return;

            var scope = TargetScope ?? level.Game;
            var placement = (PrefabObject)scope.Objects[ObjectId];
            Apply(level, ref levelState, placement, scope, _cachedValue);
        }

        private void Apply(Level level, ref LevelState levelState, PrefabObject placement, IObjectScope scope,
            PrefabId newValue)
        {
            var counter = TargetCounter ?? level.Settings;
            var syncLevelState = scope.Equals(level.Game);

            if (placement.PrefabId.IsEnabled())
                PrefabMaterializer.DestroyPlacement(placement, scope, syncLevelState, ref levelState);

            placement.PrefabId = newValue;

            if (newValue.IsEnabled())
                PrefabMaterializer.MaterializePlacement(placement, scope, counter, level, syncLevelState,
                    ref levelState);
        }
    }
}