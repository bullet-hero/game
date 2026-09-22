using System;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations
{
    public class OpLevelChangeObjectType : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_type";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private ObjectType _targetType;

        private RectObject _cachedOldObject;
        private RectObject _cachedNewObject;

        // Exactly one of the two is in the level at any moment and the other is the one this holds,
        // so the answer is one whichever way round the operation currently stands.
        public override int RetainedObjects => _cachedOldObject == null ? 0 : 1;

        public void Init(ObjectId objectId, ObjectType targetType)
        {
            ObjectId = objectId;
            _targetType = targetType;
        }

        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _targetType = default;
            _cachedOldObject = null;
            _cachedNewObject = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;

            if (_cachedNewObject == null)
            {
                _cachedOldObject = scope.Objects[ObjectId];
                // A PrefabObject placement carries a materialized subtree (see PrefabMaterializer) a
                // generic type swap has no way to correctly tear down/recreate - never a valid target
                // or source of this op (no UI should ever offer it either way).
                if (_cachedOldObject is PrefabObject)
                    throw new InvalidOperationException("Cannot change the type of a PrefabObject placement.");

                _cachedNewObject = CreateObject(_targetType);
                _cachedNewObject.Update(_cachedOldObject);
            }

            scope.Objects.Remove(ObjectId);
            if (syncLevelState) StateBuilder.RemoveObject(ObjectId, ref levelState);

            scope.Objects.Add(_cachedNewObject.ObjectId, _cachedNewObject);
            if (syncLevelState) StateBuilder.AddObject(_cachedNewObject, scope, ref levelState, level.Settings.Fps);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;

            scope.Objects.Remove(ObjectId);
            if (syncLevelState) StateBuilder.RemoveObject(ObjectId, ref levelState);

            scope.Objects.Add(_cachedOldObject.ObjectId, _cachedOldObject);
            if (syncLevelState) StateBuilder.AddObject(_cachedOldObject, scope, ref levelState, level.Settings.Fps);
        }

        private static RectObject CreateObject(ObjectType type) => type switch
        {
            ObjectType.RectObject => new RectObject(),
            ObjectType.ShapeObject => new ShapeObject(),
            ObjectType.EffectObject => new EffectObject(),
            ObjectType.TextObject => new TextObject(),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };
    }
}