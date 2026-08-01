using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    // Custom LevelEditorOperation (not EditObjectOperation<ColliderId, TextureObject>) because
    // applying the new ColliderId also needs to update levelState.TextureInstances.Colliders in
    // lockstep with the model's own ColliderId field - see ApplyState below.
    public class OpLevelObjectColliderId : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_collider_id";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;
        private ColliderId _value;
        private ColliderId _cachedValue;

        public void Init(ObjectId objectId, ColliderId value)
        {
            ObjectId = objectId;
            _value = value;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _value = ColliderId.Null;
            _cachedValue = ColliderId.Null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = (TextureObject)scope.Objects[ObjectId];
            _cachedValue = obj.ColliderId;
            obj.ColliderId = _value;
            // An object inside a Prefab template has no LevelState entry of its own to touch - see
            // KeyframeOperation's matching comment; the change reaches the canvas via
            // PrefabMaterializer.Resync instead (see EditorExtensions).
            if (scope == level.Game) ApplyState(obj, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = (TextureObject)scope.Objects[ObjectId];
            obj.ColliderId = _cachedValue;
            if (scope == level.Game) ApplyState(obj, ref levelState);
        }

        private static void ApplyState(TextureObject obj, ref LevelState levelState)
            => levelState.TextureInstances.Colliders[obj.ObjectId] = obj.ColliderId;
    }
}
