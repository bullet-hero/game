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
            // Nothing, by decision: a bare rect is a group node with no extent (empty Sizes = zero), so it
            // cannot be clicked in the viewport (PickObjectsJob). A size key (OpKeySize) seeds the unit
            // square.
        }
    }
}