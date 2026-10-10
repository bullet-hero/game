using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Resources
{
    // Sibling of OpLevelTextureResourceKind (the reimport is the caller's job). The one field whose reload
    // cannot be skipped: the format is decided at pixel upload, so only a re-decode applies or undoes it.

    /// <summary> Sets a texture resource's <see cref="TextureCompressionKind"/> - whether a device may
    /// pack the image into a lossy format. </summary>
    public class OpLevelTextureResourceCompression : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_texture_resource_compression";

        private TextureResourceId _resourceId;
        private TextureCompressionKind _compression;
        private TextureCompressionKind _previousCompression;

        public void Init(TextureResourceId resourceId, TextureCompressionKind compression)
        {
            _resourceId = resourceId;
            _compression = compression;
        }
        public override void Reset()
        {
            _resourceId = TextureResourceId.Null;
            _compression = TextureCompressionKind.Auto;
            _previousCompression = TextureCompressionKind.Auto;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            _previousCompression = resource.Compression;
            resource.Compression = _compression;
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            resource.Compression = _previousCompression;
        }
    }
}
