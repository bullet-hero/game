using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;

namespace BH.GameEditor.Operations
{
    // Level scope only - unlike Framerate there is no LevelState counterpart to keep in sync
    // (SettingsGroup carries the framerate and the noise seed, not the timeline length), so the
    // whole runtime reads the length straight off Level.Settings.
    public class OpLevelSettingsFrameLength : UpdateValueOperation<int>
    {
        public override string OperationNameKey => "op_level_settings_frame_length";

        public override void Init(int value)
        {
            base.Init(FrameLengthMath.ClampFrameLength(value));
        }

        public override bool ActiveLevel => true;
        protected override int GetValue(Level level) => level.Settings.FrameLength;
        protected override void SetValue(Level level, int value) => level.Settings.FrameLength = value;
    }
}
