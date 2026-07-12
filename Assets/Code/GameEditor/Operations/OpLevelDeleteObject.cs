using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    public class OpLevelDeleteObject : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_delete_object";

        public int ObjectId { get; private set; } = IdRules.NullObjectId;

        private RectObject _cachedObject;

        public void Init(int objectId) => ObjectId = objectId;
        public override void Reset()
        {
            ObjectId = IdRules.NullObjectId;
            _cachedObject = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _cachedObject = level.Game.Objects[ObjectId];
            level.Game.Objects.Remove(ObjectId);
            StateBuilder.RemoveObject(ObjectId, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Game.Objects.Add(_cachedObject.ObjectId, _cachedObject);
            StateBuilder.AddObject(_cachedObject, ref levelState, level.Settings.Framerate);
        }
    }
}
