using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;

namespace BH.GameEditor.Operations
{
    // Touches the level and NOTHING else: no LevelState mirror, no job reads it (it reaches
    // OrientationService via GameData), so ActiveLevelState keeps its default false. A mirror would be a
    // second copy of a one-owner value.

    /// <summary> Sets the orientation a level is composed for. </summary>
    public class OpLevelSettingsOrientation : UpdateValueOperation<LevelOrientation>
    {
        public override string OperationNameKey => "op_level_settings_orientation";

        public override bool ActiveLevel => true;
        protected override LevelOrientation GetValue(Level level) => level.Settings.Orientation;
        protected override void SetValue(Level level, LevelOrientation value) =>
            level.Settings.Orientation = value;
    }
}
