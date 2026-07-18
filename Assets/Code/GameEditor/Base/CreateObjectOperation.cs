using BH.Core;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.GameEditor.Base
{
    public abstract class CreateObjectOperation<TObject> : LevelEditorOperation where TObject : RectObject, new()
    {
        private int _startFrame;
        private int _layer;
        private ObjectId _parentId;

        private OperationValueCached<TObject> _objectCache;

        public const float SecondsExists = 1f;

        public void Init(int startFrame)
        {
            _startFrame = startFrame;
            _layer = ValueRules.DefaultLayer;
            _parentId = ObjectId.Null;
        }
        public void Init(int startFrame, ObjectId parentId)
        {
            _startFrame = startFrame;
            _layer = ValueRules.DefaultLayer;
            _parentId = parentId;
        }
        // Used by right-click-to-create (see BaseTimelineView's context menu) - places the new
        // object directly on the lane the user right-clicked, instead of always DefaultLayer.
        public void Init(int startFrame, int layer, ObjectId parentId)
        {
            _startFrame = startFrame;
            _layer = layer;
            _parentId = parentId;
        }
        public override void Reset()
        {
            _startFrame = 0;
            _layer = ValueRules.DefaultLayer;
            _parentId = ObjectId.Null;
            _objectCache.Reset();
        }
        
        protected abstract string NewObjectNamePrefix { get; }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var framerate = level.Settings.Framerate;

            TObject obj;
            if (_objectCache.Initialized)
            {
                obj = _objectCache.Get();
            }
            else
            {
                var frameLength = FrameUtils.ToFrame(SecondsExists, framerate);
                // frameLength = math.min(frameLength, level.Settings.FrameLength);

                var endFrame = math.min(level.Settings.FrameLength, _startFrame + frameLength);
                var startFrame = math.max(_startFrame, endFrame - frameLength);
                var objectId = level.Settings.GetNextObjectId();

                obj = new TObject
                {
                    ObjectId = objectId,
                    ParentObjectId = _parentId,
                    Name = $"{NewObjectNamePrefix}_{objectId.value}",
                    StartFrame = startFrame,
                    EndFrame = endFrame,
                    Layer = _layer,
                };
                UpdateCreatedObject(obj);
            }

            _objectCache.Set(obj);
            level.Game.Objects.Add(obj.ObjectId, obj);
            StateBuilder.AddObject(obj, ref levelState, framerate);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = _objectCache.Get();
            level.Game.Objects.Remove(obj.ObjectId);
            StateBuilder.RemoveObject(obj.ObjectId, ref levelState);
        }

        protected abstract void UpdateCreatedObject(TObject obj);
    }
}