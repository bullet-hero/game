using BH.Core;
using BH.Core.Models.Ids;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Objects
{
    // Custom LevelEditorOperation (see OpLevelObjectColliderId) — toggling collision on/off maps
    // to the LevelState's ColliderId switching to/from the Invalid sentinel, which needs the whole
    // TextureObject (both Collider and ColliderId) to recompute correctly.
    public class OpLevelObjectCollider : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_collider";

        public int ObjectId { get; private set; } = IdRules.NullObjectId;
        private bool _value;
        private bool _cachedValue;

        public void Init(int objectId, bool value)
        {
            ObjectId = objectId;
            _value = value;
        }
        public override void Reset()
        {
            ObjectId = IdRules.NullObjectId;
            _value = false;
            _cachedValue = false;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TextureObject)level.Game.Objects[ObjectId];
            _cachedValue = obj.Collider;
            obj.Collider = _value;
            ApplyState(obj, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TextureObject)level.Game.Objects[ObjectId];
            obj.Collider = _cachedValue;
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
