using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Resources
{
    // The sibling of OpLevelTextureResourceKind, and everything that file's header says applies here
    // unchanged - including that reimporting is the caller's job. Wrap mode is worth stating twice
    // about that, since it LOOKS like the one field here that could be applied without one: the
    // texture is already in memory and Texture2D.wrapModeU is a settable property.
    //
    // It is not applied that way on purpose. TextureDecoder is the only place in this project that
    // writes a wrap mode, and poking the registry's live texture would make a second one - so the two
    // could disagree, and a reload would silently undo whatever the cheap path had done. One writer,
    // reached the same way every other authored image field is.
    //
    // IT WRITES BOTH AXES AS ONE STEP, and a caller changing one passes the other's current value.
    // The two are one authored answer about what surrounds the picture (a strip tiling horizontally
    // and clamped vertically is one intent, not two), so one entry in history is what an author
    // undoing it expects; two operations would also let a redo replay them in an order that never
    // existed.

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