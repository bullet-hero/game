using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    // Unlike every other text field this one is a string, so its runtime half lives in Core's
    // TextRegistry rather than in the unmanaged TextInstance - same split, and for the same reason,
    // as the text itself (see OpLevelObjectText).

    public class OpLevelObjectTextAppearingMask : EditObjectOperation<string, TextObject>
    {
        public override string OperationNameKey => "op_level_object_appearing_mask";

        public override bool ActiveLevel => true;
        protected override string GetValue(TextObject obj) => obj.AppearingMask;
        protected override void SetValue(TextObject obj, string value) => obj.AppearingMask = value;
        protected override string ModificationPath => Names.AppearingMask;

        public override bool ActiveState => true;
        protected override string GetValue(ref LevelState levelState)
            => StateBuilder.Texts.TryGet(ObjectId, out var entry) ? entry.Mask : string.Empty;
        protected override void SetValue(ref LevelState levelState, string value)
            => levelState.TextInstances.SetAppearingMask(ObjectId, value, StateBuilder.Texts);
    }
}
