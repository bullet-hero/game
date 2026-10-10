using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Resources
{
    // The one authored field on an image: its kind, an input to LOADING with no LevelState mirror. The
    // reimport is the caller's (LevelResourcesService.SetTextureKind): an operation is synchronous, so an
    // undo leaves the loaded texture as the redone kind made it (Docs/Architecture/LEVEL_OPERATIONS.md).

    /// <summary> Sets a texture resource's <see cref="TextureKind"/> - the author's statement of
    /// what the image is. </summary>
    public class OpLevelTextureResourceKind : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_texture_resource_kind";

        private TextureResourceId _resourceId;
        private TextureKind _kind;
        private TextureKind _previousKind;

        public void Init(TextureResourceId resourceId, TextureKind kind)
        {
            _resourceId = resourceId;
            _kind = kind;
        }
        public override void Reset()
        {
            _resourceId = TextureResourceId.Null;
            _kind = TextureKind.Auto;
            _previousKind = TextureKind.Auto;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            _previousKind = resource.Kind;
            resource.Kind = _kind;
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            resource.Kind = _previousKind;
        }
    }
}
