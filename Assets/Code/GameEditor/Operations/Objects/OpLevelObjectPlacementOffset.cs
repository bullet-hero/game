using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    // A PLACEMENT'S SLIP, and the only thing that writes its in-point. Slipping an ordinary object
    // moves its keyframes inside a span that stays put (OpLevelObjectSlip); a placement has no
    // keyframes of its own to move - its seven tracks are copies of the template root's, and
    // writing to them is undone by the next ApplyRoot - so what moves instead is where it reads the
    // template from. The result on screen is the same gesture: the content slides, the clip does
    // not.
    //
    // NO STATE HALF. What the in-point changes is every materialized copy's span, and those are
    // rewritten from the template by the resync LevelEditor runs for any operation whose target is
    // a PrefabObject (ResyncTargetedPlacements) - this operation is IObjectTargetedOperation like
    // every other EditObjectOperation, so that is free. The placement's OWN instance origin is
    // derived from the offset rather than stored beside it (PlacementTrimMath.InstanceSpan), so
    // there is nothing here for LevelState to mirror either.
    //
    // The clamp is applied on the way IN rather than at the call site, so Undo replays the number
    // that was actually written - the same reason OpLevelObjectSlip clamps its own delta.

    /// <summary> Sets how many frames into its template a placement starts playing. </summary>
    public class OpLevelObjectPlacementOffset : EditObjectOperation<int, PrefabObject>
    {
        public override string OperationNameKey => "op_level_object_placement-offset";

        public override bool ActiveLevel => true;
        protected override int GetValue(PrefabObject obj) => obj.PlacementOffset;
        protected override void SetValue(PrefabObject obj, int value)
            => obj.PlacementOffset = PlacementTrimMath.ClampOffset(value, obj.Span);

        // Only ever recorded for a NESTED placement - one materialized as a child of an outer one,
        // which ModificationRecorder's case 1 keys by its own template-inner id. A level-scoped
        // placement owns this field outright, so nothing is recorded there (TryResolveTarget finds
        // no owner) and no override is spent saying what the object already says.
        protected override int ModificationField => ModificationFields.PlacementOffset;

        public override bool ActiveState => false;
    }
}
