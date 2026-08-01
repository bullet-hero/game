using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    /// <summary>
    /// Drag-to-move on GlobalTimelineView: shifts StartFrame/EndFrame (preserving duration)
    /// and Layer atomically in one undo step. Unlike OpLevelObjectStartFrame/EndFrame/Layer
    /// (EditObjectOperation, one field each - dragging via those would need 3 separate undo
    /// presses to fully revert one drag gesture), this is a direct LevelEditorOperation so all
    /// 3 fields move together. Delta clamping (frame/layer bounds) happens in the caller before
    /// Init, same convention as the single-field ops.
    /// </summary>
    public class OpLevelObjectMove : LevelEditorOperation, IObjectTargetedOperation
    {
        public ObjectId ObjectId;
        public int DeltaFrame;
        public int DeltaLayer;

        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private int _prevStart;
        private int _prevEnd;
        private int _prevLayer;

        public override string OperationNameKey => "op_level_object_move";

        public void Init(ObjectId objectId, int deltaFrame, int deltaLayer)
        {
            ObjectId = objectId;
            DeltaFrame = deltaFrame;
            DeltaLayer = deltaLayer;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            DeltaFrame = 0;
            DeltaLayer = 0;
            _prevStart = 0;
            _prevEnd = 0;
            _prevLayer = 0;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = scope.Objects[ObjectId];
            _prevStart = obj.StartFrame;
            _prevEnd = obj.EndFrame;
            _prevLayer = obj.Layer;

            obj.StartFrame = _prevStart + DeltaFrame;
            obj.EndFrame = _prevEnd + DeltaFrame;
            obj.Layer = _prevLayer + DeltaLayer;

            // A moved object inside a Prefab template has no LevelState entry of its own to touch -
            // see KeyframeOperation's matching comment; the change reaches the canvas via
            // PrefabMaterializer.Resync instead (see EditorExtensions).
            if (scope == level.Game)
                Apply(ref levelState, obj.StartFrame, obj.EndFrame, obj.Layer, level.Settings.Framerate);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = scope.Objects[ObjectId];
            obj.StartFrame = _prevStart;
            obj.EndFrame = _prevEnd;
            obj.Layer = _prevLayer;

            if (scope == level.Game)
                Apply(ref levelState, _prevStart, _prevEnd, _prevLayer, level.Settings.Framerate);
        }

        private void Apply(ref LevelState levelState, int startFrame, int endFrame, int layer, int framerate)
        {
            levelState.Ids.Frame2Id.Remove(ObjectId);
            levelState.Ids.Frame2Id.Add(startFrame, endFrame, ObjectId);
            levelState.Instances.Layers[ObjectId] = layer;
            levelState.Instances.SetFrameRange(ObjectId, startFrame, endFrame, framerate);
        }
    }
}
