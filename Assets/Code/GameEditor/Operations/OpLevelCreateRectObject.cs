using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpLevelCreateRectObject : CreateObjectOperation<RectObject>
    {
        public override string OperationNameKey => "op_game_create-rect-object";

        protected override string NewObjectNamePrefix => "Rect";

        protected override void UpdateCreatedObject(RectObject obj)
        {
            
        }
    }
}