using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    // Unlike OpLevelObjectColliderId next door, this does NOT need a hand-written
    // LevelEditorOperation for its side-channel LevelState write: the value stored in
    // ShapeInstances.Shaders is not this field, it is what this field RESOLVES to, and
    // ResyncsShaderVerdict already recomputes that from the model on both Redo and Undo. Writing
    // the enum into LevelState as well would mean two places deciding the same thing.

    public class OpLevelObjectShaderType : EditObjectOperation<ShaderType, ShapeObject>
    {
        public override string OperationNameKey => "op_level_object_shader_type";

        public override bool ActiveLevel => true;
        protected override ShaderType GetValue(ShapeObject obj) => obj.ShaderType;
        protected override void SetValue(ShapeObject obj, ShaderType value) => obj.ShaderType = value;
        protected override int ModificationField => ModificationFields.Shader;

        protected override bool ResyncsShaderVerdict => true;
    }
}
