using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Resources
{
    // Sibling of OpLevelTextureResourceKind (the reimport is the caller's job). A bare filterMode write looks
    // free, but TextureDecoder is the only writer of these properties; a second one lets a reload revert it.

    /// <summary> Sets a texture resource's <see cref="TextureSampling"/> - whether the image is drawn
    /// crisp or blurred. </summary>
    public class OpLevelTextureResourceSampling : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_texture_resource_sampling";

        private TextureResourceId _resourceId;
        private TextureSampling _sampling;
        private TextureSampling _previousSampling;

        public void Init(TextureResourceId resourceId, TextureSampling sampling)
        {
            _resourceId = resourceId;
            _sampling = sampling;
        }
        public override void Reset()
        {
            _resourceId = TextureResourceId.Null;
            _sampling = TextureSampling.Auto;
            _previousSampling = TextureSampling.Auto;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            _previousSampling = resource.Sampling;
            resource.Sampling = _sampling;
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            resource.Sampling = _previousSampling;
        }
    }
}
