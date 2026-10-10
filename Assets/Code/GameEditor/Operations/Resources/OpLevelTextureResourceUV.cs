using BH.Core;
using BH.Core.Extensions;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Resources
{
    // The one texture field that applies itself: a UV rect is the DEFAULT MAPPING the registry hands to
    // objects with an empty UVs track, so the registry is its only writer (no reload, symmetric Undo). It
    // takes RegistryManager like OpLevelAddTextureResource: both halves must travel together.

    /// <summary> Sets a texture resource's own tiling/offset - the mapping every object using the
    /// image falls back to. </summary>
    public class OpLevelTextureResourceUV : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_texture_resource_uv";

        private TextureResourceId _resourceId;
        private RegistryManager _registryManager;
        private Vector4Value _uv;
        private Vector4Value _previousUV;

        public void Init(TextureResourceId resourceId, Vector4Value uv, RegistryManager registryManager)
        {
            _resourceId = resourceId;
            _uv = uv;
            _registryManager = registryManager;
        }

        public override void Reset()
        {
            _resourceId = TextureResourceId.Null;
            _registryManager = null;
            _uv = null;
            _previousUV = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            _previousUV = resource.TextureResourceUV.Copy();
            Apply(resource, _uv, ref levelState);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_previousUV == null) return;
            if (!level.Resources.Textures.TryGetValue(_resourceId, out var resource)) return;

            Apply(resource, _previousUV, ref levelState);
        }

        // The value is COPIED into the model rather than stored by reference: this operation is
        // pooled and the caller's instance is the one a field keeps editing, so sharing it would let
        // the next edit rewrite what undo is supposed to restore.
        private void Apply(SDK.Models.Resources.TextureResource resource, Vector4Value value,
            ref LevelState levelState)
        {
            resource.TextureResourceUV.Update(value);

            var uv = resource.TextureResourceUV.ToFloat4();
            _registryManager?.Textures.SetTextureUV(_resourceId, uv);
            levelState.ShapeInstances.SetTextureUV(_resourceId, uv);
        }
    }
}
