using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;

namespace BH.GameEditor.Operations
{
    // TOUCHES THE LEVEL AND NOTHING ELSE, unlike Framerate and Seed beside it, and that is the point
    // worth stating rather than a shortcut: nothing in LevelState mirrors this value and no job
    // reads it. The orientation is authoring metadata that leaves the level and reaches
    // Services.Root's OrientationService through GameData - the simulation never learns about it, in
    // the same way Layer's authored value and a FrameSpan's anchors stay out of the jobs that draw
    // with them.
    //
    // ActiveLevelState therefore keeps its default of false. Adding a LevelState half "for symmetry"
    // would mean a second copy of a value with one owner, which is the desync OpLevelSettingsSeed's
    // own header warns about for the opposite case - there the two targets genuinely hold DIFFERENT
    // numbers, and here there is only one.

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
