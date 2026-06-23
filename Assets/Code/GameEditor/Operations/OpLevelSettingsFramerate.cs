using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    public class OpLevelSettingsFramerate : UpdateValueOperation<int>
    {
        public override string OperationNameKey => "op_level_settings_framerate";
        
        public override void Init(int value)
        {
            FrameRules.AssertFramerate(value);
            base.Init(value);
        }

        public override bool ActiveLevel => true;
        protected override int GetValue(Level level) => level.Settings.Framerate;
        protected override void SetValue(Level level, int value) => level.Settings.Framerate = value;

        public override bool ActiveLevelState => true;
        protected override int GetValue(ref LevelState levelState) => levelState.Settings.Framerate;
        protected override void SetValue(ref LevelState levelState, int value) => levelState.Settings.Framerate = value;
    }
}