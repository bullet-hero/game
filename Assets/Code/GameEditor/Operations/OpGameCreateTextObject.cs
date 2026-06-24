using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpGameCreateTextObject : CreateObjectOperation<TextObject>
    {
        public override string OperationNameKey => "op_game_create-text-object";

        protected override void UpdateObject(TextObject obj)
        {
            
        }
    }
}