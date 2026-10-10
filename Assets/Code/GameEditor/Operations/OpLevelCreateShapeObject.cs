using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpLevelCreateShapeObject : CreateObjectOperation<ShapeObject>
    {
        // The key still says "texture": it is a localization key, not a display string. The name prefix below
        // is authored content saved into RectObject.Name, so it follows the rename.

        public override string OperationNameKey => "op_game_create-texture-object";

        protected override string NewObjectNamePrefix => "Shape";

        protected override void UpdateCreatedObject(ShapeObject obj)
        {
            // Seeded here as in CreateObjectOperation: an empty Sizes track reads as zero (defaults.size),
            // right for a group node and invisible for a shape.
            SizeSeed.Seed(obj, SizeSeed.For(obj, Settings));
        }
    }
}