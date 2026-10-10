using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using Unity.Mathematics;

namespace BH.GameEditor.Operations
{
    // The one create that can arrive already pointing at something: placing a prefab is two writes that
    // cannot be grouped operations (OpLevelObjectPrefabId needs the id minted in this Redo), so seeding makes
    // ONE history node. Decided at Init; with PrefabId.Null this is the plain operation.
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
