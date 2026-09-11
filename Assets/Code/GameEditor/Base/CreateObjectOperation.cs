using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.GameEditor.Base
{
    // The non-generic surface every creation shares, in the same role IKeyframeOperation plays for
    // keyframes: a caller that creates one of several object types from one code path holds a
    // TObject it cannot name (each leaf closes the generic over its own), and the type parameter
    // buys it nothing - what it needs is the frame, the parent and the position.

    /// <summary> Creation of an object at a chosen position, callable without naming its type. </summary>
    public interface ICreateObjectOperation
    {
        /// <summary> What was created - valid only after this has been executed once, and
        /// <see cref="ObjectId.Null"/> before that. </summary>
        ObjectId CreatedObjectId { get; }

        /// <summary> Creation at a chosen position, seeding one Position keyframe on the new
        /// object's own first frame. </summary>
        void Init(int startFrame, ObjectId parentId, float2 position);
    }

    public abstract class CreateObjectOperation<TObject> : LevelEditorOperation, ICreateObjectOperation
        where TObject : RectObject, new()
    {
        private int _startFrame;
        private int _requestedLayer;
        private ObjectId _parentId;

        // Seeded as part of creation rather than by a keyframe operation running after it, because a
        // "create it right here" gesture is ONE edit: the object and where it sits are the same
        // decision, and a caller adding the keyframe itself would need the new id first, which only
        // exists once the create has already been committed - three undo steps for one gesture.
        private float2? _startPosition;

        private OperationValueCached<TObject> _objectCache;

        public const float SecondsExists = 1f;

        public ObjectId CreatedObjectId => _objectCache.Initialized ? _objectCache.Get().ObjectId : ObjectId.Null;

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
        /// <summary> Creation at a chosen position - the viewport's own "create it here", which
        /// seeds one Position keyframe on the new object's first frame. </summary>
        public void Init(int startFrame, ObjectId parentId, float2 position)
        {
            _startFrame = startFrame;
            _requestedLayer = ValueRules.DefaultLayer;
            _parentId = parentId;
            _startPosition = position;
        }
        public override void Reset()
        {
            _startFrame = FrameRules.NoFrame;
            _requestedLayer = ValueRules.DefaultLayer;
            _parentId = ObjectId.Null;
            _startPosition = null;
            _objectCache.Reset();
        }

        protected abstract string NewObjectNamePrefix { get; }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var framerate = level.Settings.Fps;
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
                var frameDuration = FrameUtils.ToFrameCount(SecondsExists, framerate);
                var objectId = (TargetCounter ?? level.Settings).GetNextObjectId();

                var scopeDuration = scope is IFrameDuration ownTimeline
                    ? ownTimeline.FrameDuration
                    : level.Settings.FrameDuration;
                var parentSpan = FrameSpanFitMath.GetParentSpan(scope, _parentId, scopeDuration);

                // The span is resolved BEFORE the layer, because the layer search is a question
                // about the frames this object will actually occupy - see LayerMath. Asked the
                // other way round it would have to be answered against the whole level again.
                var span = FrameSpanFitMath.Fit(new FrameSpan(_startFrame, frameDuration), parentSpan);
                var layer = FindFirstFreeLayer(scope, _requestedLayer, _parentId, span);

                obj = new TObject
                {
                    ObjectId = objectId,
                    ParentObjectId = _parentId,
                    Name = $"{NewObjectNamePrefix}_{objectId.value}",
                    Span = span,
                    Layer = layer,
                };
                UpdateCreatedObject(obj);

                // The object's own first frame, which as a LOCAL frame is FrameRules.MinFrame like
                // any other first frame - Positions are stored local to
                // the span (see root CLAUDE.md on frames and spans), and a single keyframe holds for
                // the object's whole life anyway.
                if (_startPosition is { } position)
                    obj.Positions.Add(new PosKey(new Vector2Value(position.x, position.y), FrameRules.MinFrame));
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
        protected static int FindFirstFreeLayer(IObjectScope scope, int startLayer, ObjectId parentId,
            FrameSpan window)
            => LayerMath.FindFirstFreeLayer(scope, startLayer, parentId, window);

        protected abstract void UpdateCreatedObject(TObject obj);
    }
}