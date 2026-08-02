using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEndFrame : EditObjectOperation<int, RectObject>
    {
        public override string OperationNameKey => "op_level_object_end_frame";

        // Frame2Id stores [start,end] as a single interval keyed by ObjectId, so any edit
        // to one bound has to remove+re-add the interval with the other (unchanged) bound.
        private int _pairedStartFrame;
        private int _previousEnd;
        // See OpLevelObjectStartFrame - EditObjectOperation.SetValue(ref LevelState, value) has
        // no access to Level/framerate, cached here so SetValue can keep RectInstancesGroup's
        // cached RectInstance.endFrame/endTime in sync (RectInstancesGroup.SetFrameRange).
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
            _pairedStartFrame = obj.StartFrame;
            _previousEnd = obj.EndFrame;
            return _previousEnd;
        }
        protected override void SetValue(RectObject obj, int value) => obj.EndFrame = value;
        protected override string ModificationPath => Names.EndFrameShort;

        public override bool ActiveState => true;
        protected override int GetValue(ref LevelState levelState) => _previousEnd;
        protected override void SetValue(ref LevelState levelState, int value)
        {
            levelState.Ids.Frame2Id.Remove(ObjectId);
            levelState.Ids.Frame2Id.Add(_pairedStartFrame, value, ObjectId);
            levelState.Instances.SetFrameRange(ObjectId, _pairedStartFrame, value, _framerate);
        }
    }
}
