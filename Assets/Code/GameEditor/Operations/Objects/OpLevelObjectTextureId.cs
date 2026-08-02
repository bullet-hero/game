using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectTextureId : EditObjectOperation<TextureResourceId, TextureObject>
    {
        public override string OperationNameKey => "op_level_object_texture_id";

        public override bool ActiveLevel => true;
        protected override TextureResourceId GetValue(TextureObject obj) => obj.TextureResourceId;
        protected override void SetValue(TextureObject obj, TextureResourceId value) => obj.TextureResourceId = value;
        protected override string ModificationPath => Names.TextureResourceId;

        public override bool ActiveState => true;
        protected override TextureResourceId GetValue(ref LevelState levelState)
            => levelState.TextureInstances.Textures[ObjectId];
        protected override void SetValue(ref LevelState levelState, TextureResourceId value)
            => levelState.TextureInstances.Textures[ObjectId] = value;
    }
}
