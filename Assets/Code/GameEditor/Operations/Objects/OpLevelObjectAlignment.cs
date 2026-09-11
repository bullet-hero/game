using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    /// <summary>
    /// The Text object's alignment grid picker sets Horizontal+Vertical alignment together as one
    /// atomic undo step (a direct LevelEditorOperation, not two EditObjectOperations) since the 3x3
    /// grid is a single visual choice, not two independently-editable fields - same reasoning as
    /// OpLevelObjectMove combining the span and Layer.
    /// </summary>
    public class OpLevelObjectAlignment : LevelEditorOperation, IObjectTargetedOperation
    {
        public ObjectId ObjectId;
        public TextObjectHorizontalAlignment Horizontal;
        public TextObjectVerticalAlignment Vertical;

        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private TextObjectHorizontalAlignment _prevHorizontal;
        private TextObjectVerticalAlignment _prevVertical;

        // Two independent fields edited atomically - see EditObjectOperation's own doc comment on
        // RecordModification for why this exists; wired by hand since this is a direct
        // LevelEditorOperation, not two EditObjectOperation leaves.
        private PrefabObject _modifiedPlacementH;
        private ModificationKey _modifiedKeyH;
        private Modification _cachedModificationH;
        private PrefabObject _modifiedPlacementV;
        private ModificationKey _modifiedKeyV;
        private Modification _cachedModificationV;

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

            _modifiedPlacementH = null;
            _modifiedKeyH = default;
            _cachedModificationH = null;
            _modifiedPlacementV = null;
            _modifiedKeyV = default;
            _cachedModificationV = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TextObject)level.Game.Objects[ObjectId];
            _prevHorizontal = obj.HorizontalAlignment;
            _prevVertical = obj.VerticalAlignment;

            obj.HorizontalAlignment = Horizontal;
            obj.VerticalAlignment = Vertical;

            levelState.TextInstances.SetAlignment(ObjectId, Horizontal, Vertical);

            // Alignment edits always resolve the object via level.Game (see obj above) regardless of
            // TargetScope, so the Modification search must match - level.Game here, not TargetScope.
            ModificationRecorder.Record(level.Game, ObjectId, ModificationFields.HorizontalAlignment, obj.HorizontalAlignment,
                out _modifiedPlacementH, out _modifiedKeyH, out _cachedModificationH);
            ModificationRecorder.Record(level.Game, ObjectId, ModificationFields.VerticalAlignment, obj.VerticalAlignment,
                out _modifiedPlacementV, out _modifiedKeyV, out _cachedModificationV);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TextObject)level.Game.Objects[ObjectId];
            obj.HorizontalAlignment = _prevHorizontal;
            obj.VerticalAlignment = _prevVertical;

            levelState.TextInstances.SetAlignment(ObjectId, _prevHorizontal, _prevVertical);

            ModificationRecorder.Revert(_modifiedPlacementH, _modifiedKeyH, _cachedModificationH);
            ModificationRecorder.Revert(_modifiedPlacementV, _modifiedKeyV, _cachedModificationV);
        }
    }
}
