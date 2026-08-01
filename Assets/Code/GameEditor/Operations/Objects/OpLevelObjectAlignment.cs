using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enum.Text;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    /// <summary>
    /// The Text object's alignment grid picker sets Horizontal+Vertical alignment together as one
    /// atomic undo step (a direct LevelEditorOperation, not two EditObjectOperations) since the 3x3
    /// grid is a single visual choice, not two independently-editable fields - same reasoning as
    /// OpLevelObjectMove combining StartFrame/EndFrame/Layer.
    /// </summary>
    public class OpLevelObjectAlignment : LevelEditorOperation, IObjectTargetedOperation
    {
        public ObjectId ObjectId;
        public TextObjectHorizontalAlignment Horizontal;
        public TextObjectVerticalAlignment Vertical;

        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private TextObjectHorizontalAlignment _prevHorizontal;
        private TextObjectVerticalAlignment _prevVertical;

        public override string OperationNameKey => "op_level_object_alignment";

        public void Init(ObjectId objectId, TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical)
        {
            ObjectId = objectId;
            Horizontal = horizontal;
            Vertical = vertical;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            Horizontal = default;
            Vertical = default;
            _prevHorizontal = default;
            _prevVertical = default;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TextObject)level.Game.Objects[ObjectId];
            _prevHorizontal = obj.HorizontalAlignment;
            _prevVertical = obj.VerticalAlignment;

            obj.HorizontalAlignment = Horizontal;
            obj.VerticalAlignment = Vertical;

            levelState.TextInstances.SetAlignment(ObjectId, Horizontal, Vertical);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TextObject)level.Game.Objects[ObjectId];
            obj.HorizontalAlignment = _prevHorizontal;
            obj.VerticalAlignment = _prevVertical;

            levelState.TextInstances.SetAlignment(ObjectId, _prevHorizontal, _prevVertical);
        }
    }
}
