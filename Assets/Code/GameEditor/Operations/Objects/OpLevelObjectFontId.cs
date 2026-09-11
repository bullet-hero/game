using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectFontId : EditObjectOperation<FontResourceId, TextObject>
    {
        public override string OperationNameKey => "op_level_object_font_id";

        public override bool ActiveLevel => true;
        protected override FontResourceId GetValue(TextObject obj) => obj.FontResourceId;
        protected override void SetValue(TextObject obj, FontResourceId value) => obj.FontResourceId = value;
        protected override int ModificationField => ModificationFields.FontResourceId;

        public override bool ActiveState => true;
        protected override FontResourceId GetValue(ref LevelState levelState)
            => levelState.TextInstances.TextInstances[ObjectId].FontResourceId;
        protected override void SetValue(ref LevelState levelState, FontResourceId value)
            => levelState.TextInstances.SetFontResourceId(ObjectId, value);
    }
}
