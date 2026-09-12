using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpLevelCreateShapeObject : CreateObjectOperation<ShapeObject>
    {
        // The key still says "texture" because it is a localization key into Addressables, not a
        // display string - renaming it here would resolve to nothing and the button would go blank.
        // The name prefix below is the opposite case: it is authored content, written into
        // RectObject.Name and saved in the level, so it follows the rename and older levels simply
        // keep the objects they already named.

        public override string OperationNameKey => "op_game_create-texture-object";

        protected override string NewObjectNamePrefix => "Shape";

        protected override void UpdateCreatedObject(ShapeObject obj)
        {
            // Seeded here rather than left to the fallback, for the same reason the position is
            // seeded in CreateObjectOperation: a created object and what it measures are one
            // decision. An empty Sizes track reads as zero now (BH.Shared.defaults.size), which is
            // right for a group node and would make a shape invisible the moment it is created.
            SizeSeed.Seed(obj, SizeSeed.For(obj, Settings));
        }
    }
}