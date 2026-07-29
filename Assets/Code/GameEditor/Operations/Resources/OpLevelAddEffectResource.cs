using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Data;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelAddEffectResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_add_effect_resource";

        private EffectData _effectData;

        public void Init(EffectData effectData) => _effectData = effectData;
        public override void Reset() => _effectData = null;

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Effects.Add(_effectData.EffectId, _effectData);
            StateBuilder.AddEffectResource(_effectData.EffectId, _effectData, ref levelState, level.Settings.Framerate);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Effects.Remove(_effectData.EffectId);
            StateBuilder.RemoveEffectResource(_effectData.EffectId, ref levelState);
        }
    }
}
