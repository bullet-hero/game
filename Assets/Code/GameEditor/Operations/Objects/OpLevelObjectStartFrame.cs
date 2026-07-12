using BH.Core;
using BH.GameEditor.Base;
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

        public override bool ActiveLevel => true;
        protected override int GetValue(RectObject obj)
        {
            _pairedEndFrame = obj.EndFrame;
            _previousStart = obj.StartFrame;
            return _previousStart;
        }
        protected override void SetValue(RectObject obj, int value) => obj.StartFrame = value;

        public override bool ActiveState => true;
        protected override int GetValue(ref LevelState levelState) => _previousStart;
        protected override void SetValue(ref LevelState levelState, int value)
        {
            levelState.Ids.Frame2Id.Remove(ObjectId);
            levelState.Ids.Frame2Id.Add(value, _pairedEndFrame, ObjectId);
        }
    }
}
