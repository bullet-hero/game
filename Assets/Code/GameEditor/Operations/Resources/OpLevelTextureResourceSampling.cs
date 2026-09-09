using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Resources
{
    // A sibling of OpLevelTextureResourceKind, and everything that file's header says applies here
    // unchanged - the reimport is the caller's job, and an undo restores the field while the texture
    // in memory keeps whatever the redone value loaded it with.
    //
    // Sampling is the one field here whose effect is a single Texture2D.filterMode write, so skipping
    // the reload looks free. It is refused for the reason the wrap operation gives at greater length:
    // TextureDecoder is the only writer of these properties, and a second one means a reload can
    // silently revert what the cheap path did.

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
