using BH.Core;
using BH.Core.Models.Ids;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Objects
{
    // Custom LevelEditorOperation (not EditObjectOperation<int, TextureObject>) because the
    // LevelState's ColliderId also folds in TextureObject.Collider (see Core.Models.Ids.ColliderId's
    // TextureObject constructor — Invalid sentinel when collision is disabled), so the state side
    // needs the full object, not just the new int value, to stay consistent with OpLevelObjectCollider.
    public class OpLevelObjectColliderId : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_collider_id";

        public int ObjectId { get; private set; } = IdRules.NullObjectId;
        private int _value;
        private int _cachedValue;

        public void Init(int objectId, int value)
        {
            ObjectId = objectId;
            _value = value;
        }
        public override void Reset()
        {
            ObjectId = IdRules.NullObjectId;
            _value = IdRules.DefaultColliderId;
            _cachedValue = IdRules.DefaultColliderId;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TextureObject)level.Game.Objects[ObjectId];
            _cachedValue = obj.ColliderId;
            obj.ColliderId = _value;
            ApplyState(obj, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TextureObject)level.Game.Objects[ObjectId];
            obj.ColliderId = _cachedValue;
            ApplyState(obj, ref levelState);
        }

        private static void ApplyState(TextureObject obj, ref LevelState levelState)
        {
            var instance = levelState.TextureInstances.TextureInstances[obj.ObjectId];
            instance.ColliderId = new ColliderId(obj);
            levelState.TextureInstances.TextureInstances[obj.ObjectId] = instance;
        }
    }
}
