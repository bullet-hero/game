using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Shared.Logging;

namespace BH.GameEditor.Operations.Objects
{
    // Unpacking, in the sense Unity's own Prefab menu means it: the link to the template goes, every
    // object the placement materialized stays exactly where it is as an ordinary object. Nothing is
    // created, destroyed or moved - see the SDK's PrefabFlattenUtils for why a flatten is pure
    // bookkeeping removal, and why it always takes the placement's whole chain of PrefabObjects
    // rather than the one the author pointed at.
    //
    // THE MATERIALIZER IS NEVER CALLED HERE, and that is the whole difference from
    // OpLevelObjectPrefabId: destroying a placement deletes the copies it owns, which is the exact
    // opposite of what this does. The copies are what survives.

    /// <summary> Turns one prefab placement, and every placement it materialized, into plain objects. </summary>
    public class OpLevelObjectPrefabFlatten : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_prefab_flatten";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private readonly List<ObjectId> _chain = new();
        private readonly List<PrefabObject> _cached = new();

        public void Init(ObjectId objectId)
        {
            ObjectId = objectId;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _chain.Clear();
            _cached.Clear();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope.Equals(level.Game);

            if (_cached.Count == 0 && !Collect(scope)) return;

            for (var i = 0; i < _chain.Count; i++)
                Write(level, scope, syncLevelState, ref levelState,
                    PrefabFlattenUtils.Flatten(_cached[i]));
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope.Equals(level.Game);

            for (var i = 0; i < _cached.Count; i++)
                Write(level, scope, syncLevelState, ref levelState, _cached[i]);
        }

        // Collected on the first Redo and kept, exactly as OpLevelChangeObjectType caches its two
        // instances: the chain is read off ObjectIds tables that this very operation clears, so a
        // second Redo would find nothing left to walk.
        private bool Collect(IObjectScope scope)
        {
            if (!scope.Objects.TryGetValue(ObjectId, out var obj) || obj is not PrefabObject placement)
            {
                BHLogger.LogError<OpLevelObjectPrefabFlatten>(
                    $"Object {ObjectId.value} is not a prefab placement - nothing to flatten");
                return false;
            }

            // A placement that is itself one of ANOTHER placement's materialized copies is not the
            // author's to flatten: the owner's next resync writes it back from the template, so the
            // flatten would silently undo itself. The owner is what has to be flattened, and it
            // takes this one along.
            if (PrefabMaterializer.TryFindOwningPlacement(scope, ObjectId, out var owner))
            {
                BHLogger.LogError<OpLevelObjectPrefabFlatten>(
                    $"Object {ObjectId.value} is materialized by placement {owner.ObjectId.value} - " +
                    "flatten that one instead");
                return false;
            }

            PrefabFlattenUtils.CollectChain(scope, placement, _chain);
            foreach (var id in _chain)
                _cached.Add((PrefabObject)scope.Objects[id]);
            return true;
        }

        // PrefabObject and RectObject differ in LevelState by their ObjectType tag alone (see
        // LevelStateBuilder.AddObject), so there is no in-place field to rewrite - the entry leaves
        // and comes back under the same id, which is what OpLevelChangeObjectType does for the same
        // reason.
        private void Write(Level level, IObjectScope scope, bool syncLevelState, ref LevelState levelState,
            RectObject obj)
        {
            scope.Objects[obj.ObjectId] = obj;

            if (!syncLevelState) return;
            if (levelState.Instances.Instances.ContainsKey(obj.ObjectId))
                StateBuilder.RemoveObject(obj.ObjectId, ref levelState);
            StateBuilder.AddObject(obj, scope, ref levelState, level.Settings.Fps);
        }
    }
}
