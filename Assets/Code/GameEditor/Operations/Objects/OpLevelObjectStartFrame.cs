using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectStartFrame : EditObjectOperation<int, RectObject>
    {
        public override string OperationNameKey => "op_level_object_start_frame";

        // Frame2Id stores [start,end] as a single interval keyed by ObjectId, so any edit
        // to one bound has to remove+re-add the interval with the other (unchanged) bound.
        private int _pairedEndFrame;
        private int _previousStart;
        // EditObjectOperation.SetValue(ref LevelState, value) has no access to Level/framerate -
        // cached here from the Redo/Undo override below (Level-side always runs first per
        // EditObjectOperation.Redo/Undo(Level,LevelMeta,ref LevelState)) so SetValue can keep
        // RectInstancesGroup's cached RectInstance.startFrame/startTime in sync (see
        // RectInstancesGroup.SetFrameRange) - without it the simulation kept evaluating this
        // object's keyframes against its stale original StartFrame from level load.
        private int _framerate;

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _framerate = level.Settings.Framerate;
            base.Redo(level, meta, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _framerate = level.Settings.Framerate;
            base.Undo(level, meta, ref levelState);
        }

        public override bool ActiveLevel => true;
        protected override int GetValue(RectObject obj)
        {
            _pairedEndFrame = obj.EndFrame;
            _previousStart = obj.StartFrame;
            return _previousStart;
        }
        protected override void SetValue(RectObject obj, int value) => obj.StartFrame = value;
        protected override string ModificationPath => Names.StartFrameShort;

        public override bool ActiveState => true;
        protected override int GetValue(ref LevelState levelState) => _previousStart;
        protected override void SetValue(ref LevelState levelState, int value)
        {
            levelState.Ids.Frame2Id.Remove(ObjectId);
            levelState.Ids.Frame2Id.Add(value, _pairedEndFrame, ObjectId);
            levelState.Instances.SetFrameRange(ObjectId, value, _pairedEndFrame, _framerate);
        }
    }
}
