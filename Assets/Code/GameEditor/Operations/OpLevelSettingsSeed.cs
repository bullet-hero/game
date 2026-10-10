using BH.Core;
using BH.Core.Models.Groups;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    // The two targets hold DIFFERENT numbers: Level.Settings.Seed is what the author typed (NullSeed
    // included), LevelState.Settings.Seed is what playback runs on (never zero, via SettingsGroup). A launch
    // override (LevelPlayerInfo.Seed) outranks both and does not exist in the editor preview.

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
