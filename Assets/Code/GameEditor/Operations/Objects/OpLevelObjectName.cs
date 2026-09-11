using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectName : EditObjectOperation<string, RectObject>
    {
        public override string OperationNameKey => "op_level_object_name";

        public override bool ActiveLevel => true;
        protected override string GetValue(RectObject obj) => obj.Name;
        protected override void SetValue(RectObject obj, string value) => obj.Name = value;
        protected override int ModificationField => ModificationFields.Name;
    }
}
