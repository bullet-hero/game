using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpLevelCreateEffectObject : CreateObjectOperation<EffectObject>
    {
        public override string OperationNameKey => "op_game_create-effect-object";

        protected override string NewObjectNamePrefix => "Effect";

        protected override void UpdateCreatedObject(EffectObject obj)
        {
            // Nothing, like a bare rect - see OpLevelCreateRectObject. An effect's particles carry
            // their own geometry and the graph is not scaled by the object's rect
            // (RectTransform2D.ApplyToNoSize), so a zero rect costs it no visibility; what it costs is
            // the click target, which the picker answers with the particles' own bounds instead.
        }
    }
}