using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpLevelCreateTextureObject : CreateObjectOperation<TextureObject>
    {
        public override string OperationNameKey => "op_game_create-texture-object";

        protected override void UpdateCreatedObject(TextureObject obj)
        {
            
        }
    }
}