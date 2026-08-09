using BH.Core;
using BH.Core.Models.Groups;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    // Unlike Framerate, the two targets do NOT hold the same number. Level.Settings.Seed is what the
    // author typed, LevelRules.NullSeed included; LevelState.Settings.Seed is what playback
    // actually runs on, which is never invalid - clearing the field means "reroll", so the state
    // side resolves through SettingsGroup and lands on a generated seed instead of zero.
    //
    // A launch-time override (LevelPlayerInfo.Seed) outranks both, but only exists once a level is
    // launched - inside the editor's own preview there is none, which is why this writes the
    // authored seed straight through.

    public class OpLevelSettingsSeed : UpdateValueOperation<int>
    {
        public override string OperationNameKey => "op_level_settings_seed";

        public override void Init(int value)
        {
            base.Init(LevelRules.ClampSeed(value));
        }

        public override bool ActiveLevel => true;
        protected override int GetValue(Level level) => level.Settings.Seed;
        protected override void SetValue(Level level, int value)
        {
            // Init clamps, so this only fires on a value that reached the model some other way -
            // an Undo restoring a number written before the clamp existed, say.
            LevelRules.AssertSeedInput(value);
            level.Settings.Seed = value;
        }

        public override bool ActiveLevelState => true;
        protected override int GetValue(ref LevelState levelState) => unchecked((int)levelState.Settings.Seed);
        protected override void SetValue(ref LevelState levelState, int value) =>
            levelState.Settings.Seed = SettingsGroup.ResolveSeed(LevelRules.NullSeed, value);
    }
}
