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
    // texture is already in memory and Texture2D.wrapMode is a settable property.
    //
    // It is not applied that way on purpose. TextureDecoder is the only place in this project that
    // writes a wrap mode, and poking the registry's live texture would make a second one - so the two
    // could disagree, and a reload would silently undo whatever the cheap path had done. One writer,
    // reached the same way every other authored image field is.

    /// <summary> Sets a texture resource's <see cref="TextureWrapKind"/> - what the image does past
    /// its own edges. </summary>
    public class OpLevelTextureResourceWrap : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_texture_resource_wrap";

        private TextureResourceId _resourceId;
        private TextureWrapKind _wrap;
        private TextureWrapKind _previousWrap;

        public void Init(TextureResourceId resourceId, TextureWrapKind wrap)
        {
            _resourceId = resourceId;
            _wrap = wrap;
        }
        public override void Reset()
        {
            _resourceId = TextureResourceId.Null;
            _wrap = TextureWrapKind.Clamp;
            _previousWrap = TextureWrapKind.Clamp;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            _previousWrap = resource.Wrap;
            resource.Wrap = _wrap;
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            resource.Wrap = _previousWrap;
        }
    }
}
