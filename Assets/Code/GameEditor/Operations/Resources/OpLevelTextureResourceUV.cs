using BH.Core;
using BH.Core.Extensions;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Resources
{
    // The sibling of OpLevelTextureResourceKind and the four beside it, and the ONE that applies
    // itself completely. Every other authored image field is an input to LOADING - the format the
    // pixels arrive in, the filter they are sampled with, what lies past their edges - so those
    // operations write the model and leave the reimport to the caller, keeping TextureDecoder the
    // single writer of anything on the Texture itself.
    //
    // A UV rect writes nothing on the Texture. It is the DEFAULT MAPPING the texture registry hands
    // out, consulted by an object whose own UVs track is empty (FrameMath.GetGlobalUV's empty-slice
    // fallback), so the registry is its only writer and this operation can simply move it - no file
    // read, no material churn, no BatchMaterialID moving under the render path. Which is also why
    // Undo is genuinely symmetric here rather than "undo the model and reimport again".
    //
    // It therefore takes the RegistryManager the way OpLevelAddTextureResource does: the registry is
    // not reachable from Level or LevelState, and both halves of the change have to travel together
    // or a redo would restore the number without the picture following it.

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
