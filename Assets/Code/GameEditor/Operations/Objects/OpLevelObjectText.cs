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
        protected override int ModificationField => ModificationFields.Text;

        public override bool ActiveState => true;

        // The group now holds the AUTHORED IString rather than a resolved string, so undo restores
        // the authored value with every language it carried - previously a Localized text survived an
        // undo as whichever single language happened to be active.
        protected override IString GetValue(ref LevelState levelState)
            => levelState.Texts.TryGet(ObjectId, out var entry) && entry.Source != null
                ? entry.Source.Copy()
                : new StringValue(levelState.Texts.Get(ObjectId));
        protected override void SetValue(ref LevelState levelState, IString value)
            => levelState.Texts.SetText(ObjectId, value);
    }
}
