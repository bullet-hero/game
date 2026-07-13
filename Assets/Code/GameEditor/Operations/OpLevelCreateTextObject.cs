using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpLevelCreateTextObject : CreateObjectOperation<TextObject>
    {
        public override string OperationNameKey => "op_game_create-text-object";

        protected override string NewObjectNamePrefix => "Text";

        protected override void UpdateCreatedObject(TextObject obj)
        {
            
        }
    }
}