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
    // bookkeeping removal, and why a nested copy has to be either flattened WITH the placement or
    // rebased onto the host's ids - never simply left alone.
    //
    // THE MATERIALIZER IS NEVER CALLED HERE, and that is the whole difference from
    // OpLevelObjectPrefabId: destroying a placement deletes the copies it owns, which is the exact
    // opposite of what this does. The copies are what survives.

    // RECURSIVE IS THE OLD BEHAVIOUR AND IS NOT THE DEFAULT ANY MORE. "Flatten this prefab" asks
    // about the placement the author pointed at; taking every template nested inside it as well was
    // a consequence of how the data is laid out rather than of what was asked, and it is
    // irreversible in the sense that matters - the inner templates go on existing, but nothing in
    // the level is linked to them any more. Top-only keeps each nested copy as a real placement of
    // its own template, which is what an author means by "unpack one level". The SDK's
    // PrefabFlattenUtils header carries why that needs the rebase, and why it cannot be done by
    // simply leaving the copy alone.

    /// <summary> Turns one prefab placement into plain objects - with, or without, every placement
    /// nested inside it. </summary>
    public class OpLevelObjectPrefabFlatten : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_prefab_flatten";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private readonly List<ObjectId> _chain = new();
        private readonly List<PrefabObject> _cached = new();
        private readonly List<PrefabObject> _nested = new();
        private readonly List<Dictionary<ObjectId, ObjectId>> _nestedTables = new();

        private bool _recursive;

        public void Init(ObjectId objectId, bool recursive = false)
        {
            ObjectId = objectId;
            _recursive = recursive;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _recursive = false;
            _chain.Clear();
            _cached.Clear();
            _nested.Clear();
            _nestedTables.Clear();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope.Equals(level.Game);

            if (_cached.Count == 0 && !Collect(scope)) return;

            // The rebase reads the placement's own table, so it runs BEFORE the flatten drops it.
            for (var i = 0; i < _nested.Count; i++)
                PrefabFlattenUtils.TryRebaseNested(_nested[i], _cached[0]);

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

            // A rebased table is a WRITE INTO A LIVING OBJECT rather than a replaced entry, so it
            // is the one half of this operation that Write above cannot put back.
            for (var i = 0; i < _nested.Count; i++)
            {
                _nested[i].ObjectIds.Clear();
                foreach (var pair in _nestedTables[i])
                    _nested[i].ObjectIds[pair.Key] = pair.Value;
            }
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

            if (_recursive)
            {
                PrefabFlattenUtils.CollectChain(scope, placement, _chain);
                foreach (var id in _chain)
                    _cached.Add((PrefabObject)scope.Objects[id]);
                return true;
            }

            // Top only: this placement flattens, and every copy it materialized directly stays a
            // placement - PROVIDED its table can be moved into the host's ids. One that cannot is
            // flattened along with its own chain instead, which is always correct and is the only
            // way a copy may be left holding a table nothing in this scope can resolve.
            _chain.Add(ObjectId);
            _cached.Add(placement);

            PrefabFlattenUtils.CollectDirectNested(scope, placement, _nested);
            for (var i = _nested.Count - 1; i >= 0; i--)
            {
                if (CanRebase(_nested[i], placement))
                {
                    _nestedTables.Insert(0, new Dictionary<ObjectId, ObjectId>(_nested[i].ObjectIds));
                    continue;
                }

                BHLogger.LogWarning<OpLevelObjectPrefabFlatten>(
                    $"Nested placement {_nested[i].ObjectId.value} cannot be rebased onto the host - " +
                    "flattening it as well");
                PrefabFlattenUtils.CollectChain(scope, _nested[i], _chain);
                _nested.RemoveAt(i);
            }

            for (var i = 1; i < _chain.Count; i++)
                _cached.Add((PrefabObject)scope.Objects[_chain[i]]);
            return true;
        }

        // Asked before anything is written, because the rebase itself is all-or-nothing and the
        // decision it feeds - keep this copy or flatten it - has to be made for the whole set first.
        private static bool CanRebase(PrefabObject nested, PrefabObject owner)
        {
            if (nested.ObjectIds == null || owner.ObjectIds == null) return false;

            foreach (var templateId in nested.ObjectIds.Values)
                if (!owner.ObjectIds.ContainsKey(templateId))
                    return false;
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
