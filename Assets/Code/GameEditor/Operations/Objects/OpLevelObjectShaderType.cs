using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    // Unlike OpLevelObjectColliderId this needs no side-channel write: ShapeInstances.Shaders holds what the
    // field RESOLVES to, which ResyncsShaderVerdict recomputes on Redo and Undo; writing the enum too is two
    // deciders.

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
