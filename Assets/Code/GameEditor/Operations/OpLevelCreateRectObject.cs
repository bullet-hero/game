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
            // NOTHING, AND THAT IS THE DECISION. A bare rect is a group node: it draws nothing, so it
            // has no extent of its own, and an empty Sizes track is exactly that - zero. It is also
            // why one cannot be clicked in the viewport (see PickObjectsJob) and is selected from the
            // hierarchy or a timeline instead. An author who wants a rect with a rect adds a size
            // keyframe, which seeds the unit square (OpKeySize) and brings the click back with it.
        }
    }
}