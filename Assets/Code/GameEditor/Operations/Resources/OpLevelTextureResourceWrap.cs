using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Resources
{
    // Sibling of OpLevelTextureResourceKind (the reimport is the caller's job). Not applied through
    // wrapModeU: TextureDecoder is the only writer, a reload would undo a second one. Writes BOTH axes as one
    // step (one authored answer); a caller changing one passes the other's current value.

    /// <summary> Sets a texture resource's per-axis <see cref="TextureWrapKind"/> - what the image
    /// does past its own edges. </summary>
    public class OpLevelTextureResourceWrap : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_texture_resource_wrap";

        private TextureResourceId _resourceId;
        private TextureWrapKind _wrapU;
        private TextureWrapKind _wrapV;
        private TextureWrapKind _previousWrapU;
        private TextureWrapKind _previousWrapV;

        public void Init(TextureResourceId resourceId, TextureWrapKind wrapU, TextureWrapKind wrapV)
        {
            _resourceId = resourceId;
            _wrapU = wrapU;
            _wrapV = wrapV;
        }

        public override void Reset()
        {
            _resourceId = TextureResourceId.Null;
            _wrapU = TextureWrapKind.Clamp;
            _wrapV = TextureWrapKind.Clamp;
            _previousWrapU = TextureWrapKind.Clamp;
            _previousWrapV = TextureWrapKind.Clamp;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            _previousWrapU = resource.WrapU;
            _previousWrapV = resource.WrapV;
            resource.WrapU = _wrapU;
            resource.WrapV = _wrapV;
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            resource.WrapU = _previousWrapU;
            resource.WrapV = _previousWrapV;
        }
    }
}