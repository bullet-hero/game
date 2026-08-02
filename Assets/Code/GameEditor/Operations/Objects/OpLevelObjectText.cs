using BH.Core;
using BH.Core.Extensions;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectText : EditObjectOperation<IString, TextObject>
    {
        public override string OperationNameKey => "op_level_object_text";

        public override bool ActiveLevel => true;
        protected override IString GetValue(TextObject obj) => obj.Text;
        protected override void SetValue(TextObject obj, IString value) => obj.Text = value;
        protected override string ModificationPath => Names.Text;

        public override bool ActiveState => true;
        // GetValue caches the previous runtime-resolved text as a plain StringValue for undo -
        // ToStringItem's own per-type resolution (see its TODO on the Localized branch) is what
        // SetValue defers to either way, so undo/redo never needs to special-case the value's type.
        protected override IString GetValue(ref LevelState levelState)
            => new StringValue(levelState.TextInstances.Texts[ObjectId].ToString());
        protected override void SetValue(ref LevelState levelState, IString value)
            => levelState.TextInstances.SetText(ObjectId, value.ToStringItem());
    }
}
