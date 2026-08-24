using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Resources
{
    // Writes the ONE authored field on an image: what kind of picture it is. Nothing in LevelState
    // mirrors it - a kind is an input to LOADING, so what it changes is the texture the registry
    // holds, not anything the level model or a frame reads. Re-loading the image is therefore the
    // caller's job (LevelResourcesService.SetTextureKind reimports it) and deliberately not this
    // operation's: loading is async and an operation is synchronous, exactly as
    // OpLevelAddTextureResource's own header describes for the same reason.
    //
    // So an undo restores the field and leaves the texture in memory as the redone kind loaded it,
    // until the next reimport or level load. That is the same bargain every resource operation here
    // already makes, and the reimport button is what recovers from it.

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
