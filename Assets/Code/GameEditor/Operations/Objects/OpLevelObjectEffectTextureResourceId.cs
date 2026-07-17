using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using Unity.Mathematics;

namespace BH.GameEditor.Operations.Objects
{
    // Custom LevelEditorOperation (not EditObjectOperation<int, EffectObject>) - applying a new
    // TextureResourceId also needs EffectCoreState.textureResourceUV refreshed in lockstep (the
    // UV rect is cached on this state, unlike TextureInstancesGroup.Textures which is looked up
    // fresh every frame - see EffectCoreState's own constructor). The caller resolves the UV via
    // RegistryManager.Textures.GetTextureUV before calling Init - operations don't depend on
    // RegistryManager themselves (only LevelStateBuilder is ever injected into them).
    public class OpLevelObjectEffectTextureResourceId : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_effect_texture_resource_id";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        private TextureResourceId _value;
        private float4 _uv;
        private TextureResourceId _cachedValue;
        private float4 _cachedUv;

        public void Init(ObjectId objectId, TextureResourceId textureResourceId, float4 uv)
        {
            ObjectId = objectId;
            _value = textureResourceId;
            _uv = uv;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _value = TextureResourceId.Null;
            _uv = default;
            _cachedValue = TextureResourceId.Null;
            _cachedUv = default;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (EffectObject)level.Game.Objects[ObjectId];
            _cachedValue = obj.Core.TextureResourceId;
            _cachedUv = levelState.EffectInstances.EffectCoreStates[ObjectId].textureResourceUV;
            obj.Core.TextureResourceId = _value;
            ApplyState(ObjectId, _value, _uv, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (EffectObject)level.Game.Objects[ObjectId];
            obj.Core.TextureResourceId = _cachedValue;
            ApplyState(ObjectId, _cachedValue, _cachedUv, ref levelState);
        }

        private static void ApplyState(ObjectId objectId, TextureResourceId textureResourceId, float4 uv, ref LevelState levelState)
        {
            var state = levelState.EffectInstances.EffectCoreStates[objectId];
            state.textureResourceId = textureResourceId;
            state.textureResourceUV = uv;
            levelState.EffectInstances.EffectCoreStates[objectId] = state;
        }
    }
}
