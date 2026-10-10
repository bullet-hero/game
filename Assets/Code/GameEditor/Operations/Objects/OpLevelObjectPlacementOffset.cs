using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    // A placement's SLIP, the only writer of its in-point: its tracks are template copies (ApplyRoot undoes
    // writes), so what moves is where it reads the template from. NO STATE HALF: the PrefabObject resync
    // rewrites the copies, and the instance origin is derived (PlacementTrimMath.InstanceSpan).

    /// <summary> Sets how many frames into its template a placement starts playing. </summary>
    public class OpLevelObjectPlacementOffset : EditObjectOperation<int, PrefabObject>
    {
        public override string OperationNameKey => "op_level_object_placement-offset";

        public override bool ActiveLevel => true;
        protected override int GetValue(PrefabObject obj) => obj.PlacementOffset;
        protected override void SetValue(PrefabObject obj, int value)
            => obj.PlacementOffset = PlacementTrimMath.ClampOffset(value, obj.Span);

        // Recorded only for a NESTED placement (ModificationRecorder case 1); a level-scoped placement owns
        // this field outright. The clamp is applied on the way IN, so Undo replays the number actually
        // written.
        protected override int ModificationField => ModificationFields.PlacementOffset;

        public override bool ActiveState => false;
    }
}
