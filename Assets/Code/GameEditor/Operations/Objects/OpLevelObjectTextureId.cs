using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectTextureId : EditObjectOperation<int, TextureObject>
    {
        public override string OperationNameKey => "op_level_object_texture_id";

        public override bool ActiveLevel => true;
        protected override int GetValue(TextureObject obj) => obj.TextureResourceId;
        protected override void SetValue(TextureObject obj, int value) => obj.TextureResourceId = value;

        public override bool ActiveState => true;
        protected override int GetValue(ref LevelState levelState)
            => levelState.TextureInstances.TextureInstances[ObjectId].TextureResourceId;
        protected override void SetValue(ref LevelState levelState, int value)
        {
            var instance = levelState.TextureInstances.TextureInstances[ObjectId];
            instance.TextureResourceId = value;
            levelState.TextureInstances.TextureInstances[ObjectId] = instance;
        }
    }
}
