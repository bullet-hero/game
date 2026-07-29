using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using Unity.Mathematics;

namespace BH.GameEditor.Operations.Objects
{
    // Custom LevelEditorOperation (not EditEffectResourceOperation<TextureResourceId>) - applying
    // a new TextureResourceId also needs EffectCoreState.textureResourceUV refreshed in lockstep
    // (the UV rect is cached on this state, unlike TextureInstancesGroup.Textures which is looked
    // up fresh every frame - see EffectCoreState's own constructor). The caller resolves the UV via
    // RegistryManager.Textures.GetTextureUV before calling Init - operations don't depend on
    // RegistryManager themselves (only LevelStateBuilder is ever injected into them).
    public class OpLevelObjectEffectTextureResourceId : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_effect_texture_resource_id";

        public EffectId EffectId { get; private set; } = EffectId.Null;
        private TextureResourceId _value;
        private float4 _uv;
        private TextureResourceId _cachedValue;
        private float4 _cachedUv;

        public void Init(EffectId effectId, TextureResourceId textureResourceId, float4 uv)
        {
            EffectId = effectId;
            _value = textureResourceId;
            _uv = uv;
        }
        public override void Reset()
        {
            EffectId = EffectId.Null;
            _value = TextureResourceId.Null;
            _uv = default;
            _cachedValue = TextureResourceId.Null;
            _cachedUv = default;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var effectData = level.Resources.Effects[EffectId];
            _cachedValue = effectData.Core.TextureResourceId;
            _cachedUv = levelState.EffectInstances.States[EffectId].core.textureResourceUV;
            effectData.Core.TextureResourceId = _value;
            ApplyState(EffectId, _value, _uv, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var effectData = level.Resources.Effects[EffectId];
            effectData.Core.TextureResourceId = _cachedValue;
            ApplyState(EffectId, _cachedValue, _cachedUv, ref levelState);
        }

        private static void ApplyState(EffectId effectId, TextureResourceId textureResourceId, float4 uv, ref LevelState levelState)
        {
            var state = levelState.EffectInstances.States[effectId];
            state.core.textureResourceId = textureResourceId;
            state.core.textureResourceUV = uv;
            levelState.EffectInstances.States[effectId] = state;
        }
    }
}
