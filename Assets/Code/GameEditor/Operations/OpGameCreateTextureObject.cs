using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpGameCreateTextureObject : CreateObjectOperation<TextureObject>
    {
        public override string OperationNameKey => "op_game_create-texture-object";

        protected override void UpdateObject(TextureObject obj)
        {
            
        }
    }
}