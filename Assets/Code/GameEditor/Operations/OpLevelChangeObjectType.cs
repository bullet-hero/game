using System;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations
{
    public class OpLevelChangeObjectType : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_type";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;

        private ObjectType _targetType;

        private RectObject _cachedOldObject;
        private RectObject _cachedNewObject;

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
            if (_cachedNewObject == null)
            {
                _cachedOldObject = level.Game.Objects[ObjectId];

                _cachedNewObject = CreateObject(_targetType);
                _cachedNewObject.Update(_cachedOldObject);
            }

            level.Game.Objects.Remove(ObjectId);
            StateBuilder.RemoveObject(ObjectId, ref levelState);

            level.Game.Objects.Add(_cachedNewObject.ObjectId, _cachedNewObject);
            StateBuilder.AddObject(_cachedNewObject, ref levelState, level.Settings.Framerate);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Game.Objects.Remove(ObjectId);
            StateBuilder.RemoveObject(ObjectId, ref levelState);

            level.Game.Objects.Add(_cachedOldObject.ObjectId, _cachedOldObject);
            StateBuilder.AddObject(_cachedOldObject, ref levelState, level.Settings.Framerate);
        }

        private static RectObject CreateObject(ObjectType type) => type switch
        {
            ObjectType.RectObject => new RectObject(),
            ObjectType.TextureObject => new TextureObject(),
            ObjectType.EffectObject => new EffectObject(),
            ObjectType.TextObject => new TextObject(),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };
    }
}
