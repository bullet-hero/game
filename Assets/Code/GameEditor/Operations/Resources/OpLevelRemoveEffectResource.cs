using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelRemoveEffectResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_remove_effect_resource";

        private EffectId _effectId;
        private EffectData _cachedEffectData;

        public void Init(EffectId effectId) => _effectId = effectId;
        public override void Reset()
        {
            _effectId = EffectId.Null;
            _cachedEffectData = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Effects.TryGetValue(_effectId, out var effectData)) return;

            _cachedEffectData = effectData;
            level.Resources.Effects.Remove(_effectId);
            StateBuilder.RemoveEffectResource(_effectId, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedEffectData == null) return;

            level.Resources.Effects.Add(_effectId, _cachedEffectData);
            StateBuilder.AddEffectResource(_effectId, _cachedEffectData, ref levelState, level.Settings.Framerate);
        }
    }
}
