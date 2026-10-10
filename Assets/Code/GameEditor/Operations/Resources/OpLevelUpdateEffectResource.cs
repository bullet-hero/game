using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Resources
{
    // Whole-EffectData atomic replace, one undo step (like OpLevelUpdateThemeResource): EffectEditorView's
    // Save commits a local draft; the docked InspectorEffectView uses the per-field OpLevelObjectEffectXxx
    // live.
    public class OpLevelUpdateEffectResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_update_effect_resource";

        private EffectId _effectId;
        private EffectData _newData;
        private EffectData _cachedOldData;

        public void Init(EffectId effectId, EffectData newData)
        {
            _effectId = effectId;
            _newData = newData;
        }
        public override void Reset()
        {
            _effectId = EffectId.Null;
            _newData = null;
            _cachedOldData = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Effects.TryGetValue(_effectId, out var effectData)) return;

            _cachedOldData = effectData.Copy();
            effectData.Update(_newData);

            StateBuilder.RemoveEffectResource(_effectId, ref levelState);
            StateBuilder.AddEffectResource(_effectId, effectData, ref levelState, level.Settings.Fps);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedOldData == null) return;
            if (!level.Resources.Effects.TryGetValue(_effectId, out var effectData)) return;

            effectData.Update(_cachedOldData);

            StateBuilder.RemoveEffectResource(_effectId, ref levelState);
            StateBuilder.AddEffectResource(_effectId, effectData, ref levelState, level.Settings.Fps);
        }
    }
}
