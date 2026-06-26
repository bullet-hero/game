using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpLevelCreateRectObject : CreateObjectOperation<Object>
    {
        public override string OperationNameKey => "op_game_create-rect-object";

        protected override void UpdateCreatedObject(Object obj)
        {
            
        }
    }
}