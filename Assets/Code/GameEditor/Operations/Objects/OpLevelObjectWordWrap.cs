using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectWordWrap : EditObjectOperation<bool, TextObject>
    {
        public override string OperationNameKey => "op_level_object_word_wrap";

        public override bool ActiveLevel => true;
        protected override bool GetValue(TextObject obj) => obj.WordWrap;
        protected override void SetValue(TextObject obj, bool value) => obj.WordWrap = value;
        protected override int ModificationField => ModificationFields.WordWrap;

        public override bool ActiveState => true;
        protected override bool GetValue(ref LevelState levelState) => levelState.TextInstances.TextInstances[ObjectId].WordWrap;
        protected override void SetValue(ref LevelState levelState, bool value) => levelState.TextInstances.SetWordWrap(ObjectId, value);
    }
}
