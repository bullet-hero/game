using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Resources
{
    // The sibling of OpLevelTextureResourceKind, and everything that file's header says applies here
    // unchanged: the field is an input to LOADING, so reimporting is the caller's job
    // (LevelResourcesService.SetTextureAlpha) and not this operation's, and an undo therefore leaves
    // the texture in memory as the redone value loaded it until the next reimport.
    //
    // One thing is this field's own: an Opaque claim reaches the RENDER PATH as well as the pixels.
    // Dropping the alpha channel makes ShapeInstancesGroup.IsFormatOpaque answer true, which flips
    // every Auto shader verdict resolved against this image. Nothing here does that - the reimport
    // ends in ShapeVerdictResync.ResyncAll, which is what already covers every other reason a
    // texture's opacity can move.

    /// <summary> Sets a texture resource's <see cref="TextureAlpha"/> - the author's claim about
    /// whether the image uses the alpha channel its file carries. </summary>
    public class OpLevelTextureResourceAlpha : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_texture_resource_alpha";

        private TextureResourceId _resourceId;
        private TextureAlpha _alpha;
        private TextureAlpha _previousAlpha;

        public void Init(TextureResourceId resourceId, TextureAlpha alpha)
        {
            _resourceId = resourceId;
            _alpha = alpha;
        }
        public override void Reset()
        {
            _resourceId = TextureResourceId.Null;
            _alpha = TextureAlpha.Auto;
            _previousAlpha = TextureAlpha.Auto;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            _previousAlpha = resource.Alpha;
            resource.Alpha = _alpha;
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            resource.Alpha = _previousAlpha;
        }
    }
}
