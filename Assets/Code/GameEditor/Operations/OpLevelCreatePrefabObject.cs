using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using Unity.Mathematics;

namespace BH.GameEditor.Operations
{
    // THE ONE CREATE OPERATION THAT CAN ARRIVE ALREADY POINTING AT SOMETHING, and the reason is an
    // undo step rather than convenience. Placing a prefab is two writes - the placement, and the
    // materialized copy of the template's objects - and they cannot be two operations in one group:
    // OpLevelObjectPrefabId is addressed by ObjectId, and the id is minted inside this operation's
    // own Redo, so nothing can Init the second half before the first half has already run. Seeding
    // it here is what makes "place this prefab here" one node in the history instead of two, the
    // same call CreateObjectOperation._startPosition already makes for the position keyframe.
    //
    // Seeded or not is decided at Init and never afterwards: with PrefabId.Null this is exactly the
    // operation it has always been, down to materializing nothing, so every existing caller and the
    // Inspector's own null -> X path are untouched.
    public class OpLevelCreatePrefabObject : CreateObjectOperation<PrefabObject>
    {
        public override string OperationNameKey => "op_game_create-prefab-object";

        protected override string NewObjectNamePrefix => "Prefab";

        private PrefabId _prefabId;

        /// <summary> Whether this creation also materializes a template - i.e. writes more objects
        /// into the scope than the one it creates. </summary>
        public bool SeedsPlacement => _prefabId.IsEnabled();

        /// <summary> Creation already referencing a template. </summary>
        public void Init(int startFrame, ObjectId parentId, PrefabId prefabId)
        {
            Init(startFrame, parentId);
            _prefabId = prefabId;
        }
        /// <summary> Creation at a chosen position, already referencing a template - the viewport's
        /// "place a prefab here". </summary>
        public void Init(int startFrame, ObjectId parentId, float2 position, PrefabId prefabId)
        {
            Init(startFrame, parentId, position);
            _prefabId = prefabId;
        }
        public override void Reset()
        {
            _prefabId = PrefabId.Null;
            base.Reset();
        }

        protected override void UpdateCreatedObject(PrefabObject obj)
        {
            // PrefabId.Null unless a caller seeded one, which is the ctor default and what every
            // toolbar/timeline "Add Prefab" still produces - the author then picks the target Prefab
            // through the Inspector, which goes through OpLevelObjectPrefabId's null -> X transition.
            obj.PrefabId = _prefabId;
        }

        // Materializing AFTER base.Redo and destroying BEFORE base.Undo, because both halves of
        // PrefabMaterializer address the placement through the scope it is in. The whole pair mirrors
        // OpLevelObjectPrefabId.Apply, including how the counter and the LevelState sync are resolved.

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            base.Redo(level, meta, ref levelState);
            if (!SeedsPlacement) return;

            var scope = TargetScope ?? level.Game;
            var placement = (PrefabObject)scope.Objects[CreatedObjectId];
            PrefabMaterializer.MaterializePlacement(placement, scope, TargetCounter ?? level.Settings,
                level, scope.Equals(level.Game), ref levelState);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (SeedsPlacement)
            {
                var scope = TargetScope ?? level.Game;
                var placement = (PrefabObject)scope.Objects[CreatedObjectId];
                PrefabMaterializer.DestroyPlacement(placement, scope, scope.Equals(level.Game), ref levelState);
            }

            base.Undo(level, meta, ref levelState);
        }
    }
}
