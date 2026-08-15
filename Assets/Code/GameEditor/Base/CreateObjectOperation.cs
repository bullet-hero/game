using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.GameEditor.Base
{
    public abstract class CreateObjectOperation<TObject> : LevelEditorOperation where TObject : RectObject, new()
    {
        private int _startFrame;
        private int _requestedLayer;
        private ObjectId _parentId;

        private OperationValueCached<TObject> _objectCache;

        public const float SecondsExists = 1f;

        public void Init(int startFrame)
        {
            _startFrame = startFrame;
            _requestedLayer = ValueRules.DefaultLayer;
            _parentId = ObjectId.Null;
        }
        public void Init(int startFrame, ObjectId parentId)
        {
            _startFrame = startFrame;
            _requestedLayer = ValueRules.DefaultLayer;
            _parentId = parentId;
        }
        // Used by right-click-to-create (see BaseTimelineView's context menu) - seeds the search
        // from the lane the user right-clicked instead of DefaultLayer, same FindFirstFreeLayer
        // logic as the other overloads - if that exact lane is already occupied, the object still
        // lands on the nearest free one at or above it instead of overlapping.
        public void Init(int startFrame, int layer, ObjectId parentId)
        {
            _startFrame = startFrame;
            _requestedLayer = layer;
            _parentId = parentId;
        }
        public override void Reset()
        {
            _startFrame = 0;
            _requestedLayer = ValueRules.DefaultLayer;
            _parentId = ObjectId.Null;
            _objectCache.Reset();
        }

        protected abstract string NewObjectNamePrefix { get; }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var framerate = level.Settings.Framerate;
            var scope = TargetScope ?? level.Game;

            TObject obj;
            if (_objectCache.Initialized)
            {
                obj = _objectCache.Get();
            }
            else
            {
                // SecondsExists converts straight into a DURATION now - a new object simply lives
                // for that many frames from where it was created. It used to be turned into an end
                // frame clamped against the level's own length, which both shortened an object
                // created near the end and pinned it to a bound that no longer applies: a root
                // object is allowed to run past the end of the level. What it IS bounded by is its
                // parent, which is what Fit below enforces.
                var frameDuration = FrameUtils.ToFrame(SecondsExists, framerate);
                var objectId = (TargetCounter ?? level.Settings).GetNextObjectId();
                var layer = FindFirstFreeLayer(scope, _requestedLayer, _parentId);

                var scopeDuration = scope is IFrameDuration ownTimeline
                    ? ownTimeline.FrameDuration
                    : level.Settings.FrameDuration;
                var parentSpan = FrameSpanFitMath.GetParentSpan(scope, _parentId, scopeDuration);

                obj = new TObject
                {
                    ObjectId = objectId,
                    ParentObjectId = _parentId,
                    Name = $"{NewObjectNamePrefix}_{objectId.value}",
                    Span = FrameSpanFitMath.Fit(new FrameSpan(_startFrame, frameDuration), parentSpan),
                    Layer = layer,
                };
                UpdateCreatedObject(obj);
            }

            _objectCache.Set(obj);
            scope.Objects.Add(obj.ObjectId, obj);
            // Only a level-hosted creation needs live LevelState - one nested inside a Prefab
            // template gets picked up by PrefabMaterializer.Resync instead (see EditorExtensions).
            if (scope == level.Game) StateBuilder.AddObject(obj, scope, ref levelState, framerate);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = _objectCache.Get();
            var scope = TargetScope ?? level.Game;
            scope.Objects.Remove(obj.ObjectId);
            if (scope == level.Game) StateBuilder.RemoveObject(obj.ObjectId, ref levelState);
        }

        // Toolbar/hierarchy-created objects search from DefaultLayer; timeline right-click-to-create
        // searches from the clicked lane, so an already-occupied lane doesn't overlap the new object
        // onto an existing one. The search itself moved to Core's LayerMath once a paste needed the
        // same answer without being an operation - this stays protected (not private) so
        // GameEditor.Tests can exercise it through a thin subclass wrapper, the same pattern
        // KeyframeOperationTests uses for KeyframeOperation<,,>'s protected static helpers.
        protected static int FindFirstFreeLayer(IObjectScope scope, int startLayer, ObjectId parentId)
            => LayerMath.FindFirstFreeLayer(scope, startLayer, parentId);

        protected abstract void UpdateCreatedObject(TObject obj);
    }
}