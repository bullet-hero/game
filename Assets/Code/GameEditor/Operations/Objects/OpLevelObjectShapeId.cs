using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    // Custom LevelEditorOperation (not EditObjectOperation<ShapeId, ShapeObject>) for the same reason
    // its ColliderId sibling is: applying the new ShapeId also needs levelState.ShapeInstances.Shapes
    // updated in lockstep with the model's own field - see ApplyState below.
    //
    // Deliberately does NOT resync the opaque verdict. ShapeShaderResolver proves things about ALPHA
    // - colour tracks, UV tracks, texture opacity - and geometry contributes none of them, so a
    // shape swap cannot flip the verdict.
    public class OpLevelObjectShapeId : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_shape_id";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;
        private ShapeId _value;
        private ShapeId _cachedValue;

        // See EditObjectOperation's own doc comment on RecordModification - a direct-scope edit on
        // a materialized Prefab child needs the same per-instance override treatment as any
        // EditObjectOperation leaf, but this is a direct LevelEditorOperation so it's wired by hand.
        private PrefabObject _modifiedPlacement;
        private ModificationKey _modifiedKey;
        private Modification _cachedModification;

        public void Init(ObjectId objectId, ShapeId value)
        {
            ObjectId = objectId;
            _value = value;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _value = ShapeId.Null;
            _cachedValue = ShapeId.Null;

            _modifiedPlacement = null;
            _modifiedKey = default;
            _cachedModification = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = (ShapeObject)scope.Objects[ObjectId];
            _cachedValue = obj.ShapeId;
            obj.ShapeId = _value;
            // An object inside a Prefab template has no LevelState entry of its own - see
            // KeyframeOperation's matching comment; the change reaches the canvas via
            // PrefabMaterializer.Resync instead (see EditorExtensions).
            if (scope == level.Game) ApplyState(obj, ref levelState);

            ModificationRecorder.Record(scope, ObjectId, ModificationFields.ShapeId, obj.ShapeId,
                out _modifiedPlacement, out _modifiedKey, out _cachedModification);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = (ShapeObject)scope.Objects[ObjectId];
            obj.ShapeId = _cachedValue;
            if (scope == level.Game) ApplyState(obj, ref levelState);

            ModificationRecorder.Revert(_modifiedPlacement, _modifiedKey, _cachedModification);
        }

        private static void ApplyState(ShapeObject obj, ref LevelState levelState)
            => levelState.ShapeInstances.Shapes[obj.ObjectId] = obj.ShapeId;
    }
}
