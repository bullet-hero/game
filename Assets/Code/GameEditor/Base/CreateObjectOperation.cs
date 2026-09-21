using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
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

        /// <summary> Objects whose lanes do not count as taken - the timeline's folded-away
        /// subtree. Null everywhere else. </summary>
        private ICollection<ObjectId> _ignoredLayerOwners;

        private OperationValueCached<TObject> _objectCache;

        // Set when the FIRST Redo refused for want of an id, and read by Undo - which would
        // otherwise go looking in an uninitialized _objectCache for an object that was never
        // created. A refusal has to be a no-op on BOTH halves, not just on the one that refused.
        private bool _refused;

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
        //
        // WHAT THE AUTHOR CANNOT SEE DOES NOT PUSH THE OBJECT DOWN. `ignoredLayerOwners` is the
        // set of objects FOLDED out of the timeline that made the request, and their lanes count
        // as free: those rows are not drawn, so the lane reads empty, and climbing over them put
        // a new object thirty lanes below a folded prefab in what looks like blank space.
        // Overlapping hidden content is legal authored data - see LayerMath and the fold's own
        // rule, "a fold REMOVES rows and never moves one". Null everywhere else.
        public void Init(int startFrame, int layer, ObjectId parentId,
            ICollection<ObjectId> ignoredLayerOwners = null)
        {
            _startFrame = startFrame;
            _requestedLayer = layer;
            _parentId = parentId;
            _ignoredLayerOwners = ignoredLayerOwners;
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
            _ignoredLayerOwners = null;
            _objectCache.Reset();
            _refused = false;
        }

        protected abstract string NewObjectNamePrefix { get; }

        // Read AFTER the first Redo, which is the only moment there is anything to read: the id,
        // the name, the span and the layer are all decided in there. A refused creation
        // (ObjectIdBudget) has no object and says so by describing nothing.
        public override string Describe(Level level)
        {
            if (_refused || !_objectCache.Initialized) return null;

            var obj = _objectCache.Get();
            return OperationDetails.Join(
                OperationDetails.Object(TargetScope ?? level?.Game, obj.ObjectId),
                OperationDetails.Span(obj.Span),
                "layer " + obj.Layer);
        }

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
                // Asked before anything is written, so refusing costs nothing to undo - see
                // ObjectIdBudget. A re-Redo of an already-created object never gets here at all,
                // because the id it holds was minted once and is cached.
                var counter = TargetCounter ?? (IObjectIdCounter)level.Settings;
                if (!ObjectIdBudget.TryReserve(counter, 1, $"Creating {NewObjectNamePrefix}"))
                {
                    _refused = true;
                    return;
                }

                var objectId = counter.GetNextObjectId();

                // The span is resolved BEFORE the layer, because the layer search is a question
                // about the frames this object will actually occupy - see LayerMath. Asked the
                // other way round it would have to be answered against the whole level again.
                var span = ResolveNewSpan(scope, level, framerate);
                var layer = FindFirstFreeLayer(scope, _requestedLayer, _parentId, span,
                    _ignoredLayerOwners);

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

            _refused = false;
            _objectCache.Set(obj);
            scope.Objects.Add(obj.ObjectId, obj);
            // Only a level-hosted creation needs live LevelState - one nested inside a Prefab
            // template gets picked up by PrefabMaterializer.Resync instead (see EditorExtensions).
            if (scope == level.Game) StateBuilder.AddObject(obj, scope, ref levelState, framerate);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_refused) return;

            var obj = _objectCache.Get();
            var scope = TargetScope ?? level.Game;
            scope.Objects.Remove(obj.ObjectId);
            if (scope == level.Game) StateBuilder.RemoveObject(obj.ObjectId, ref levelState);
        }

        // A NEW OBJECT WITH A PARENT SPANS IT, ANCHORED AT BOTH ENDS, and the playhead does not come
        // into it at all: "create this under what I have selected" is one decision, and an object
        // that starts wherever the clock happened to be parked lands in the middle of its parent and
        // has to be dragged out to both edges by hand every time. Anchored rather than merely copied,
        // so it keeps following the parent when that is later lengthened or shortened.
        //
        // WITHOUT A PARENT OBJECT NOTHING CHANGES: a root object in a level is bounded by nothing
        // (running past the end of the level is legal), so there is no edge to follow and no
        // sensible default length other than SecondsExists from where the author is looking. That
        // is also what keeps the layer search honest - LayerMath answers "what is occupied over
        // THESE frames", and asking it about the whole level again would make every new object climb
        // one layer higher than the last, which is the regression CollectUsedGlobalLayers' own note
        // describes.
        //
        // Inside a TEMPLATE there is always a parent object, even with the reference left unset: the
        // root is what everything hangs off (see Prefab.Root), which is why the id is resolved here
        // rather than taken as given.
        private FrameSpan ResolveNewSpan(IObjectScope scope, Level level, int framerate)
        {
            var parentId = _parentId.IsNotNull() || scope is not Prefab ? _parentId : ObjectId.PrefabRoot;
            if (scope.TryGetObject(parentId, out var parent) && parent != null)
                return parent.Span.WithAnchors(FrameAnchor.Start | FrameAnchor.End);

            // SecondsExists converts straight into a DURATION - a new object simply lives for that
            // many frames from where it was created. It used to be turned into an end frame clamped
            // against the level's own length, which both shortened an object created near the end and
            // pinned it to a bound that no longer applies.
            var frameDuration = FrameUtils.ToFrameCount(SecondsExists, framerate);

            // A template's own timeline, when that is the scope being edited: it is the root's span
            // (Prefab.Root), not a field on the scope - "an object scope carrying a timeline" is not
            // a thing a type declares any more. Unreachable while a template always answers above,
            // and kept because the fallback must not depend on that.
            var scopeDuration = scope is Prefab template
                ? template.Root.Span.FrameDuration
                : level.Settings.FrameDuration;

            return FrameSpanFitMath.Fit(new FrameSpan(_startFrame, frameDuration),
                FrameSpanFitMath.GetScopeSpan(scopeDuration));
        }

        // Toolbar/hierarchy-created objects search from DefaultLayer; timeline right-click-to-create
        // searches from the clicked lane, so an already-occupied lane doesn't overlap the new object
        // onto an existing one. The search itself moved to Core's LayerMath once a paste needed the
        // same answer without being an operation - this stays protected (not private) so
        // GameEditor.Tests can exercise it through a thin subclass wrapper, the same pattern
        // KeyframeOperationTests uses for KeyframeOperation<,,>'s protected static helpers.
        protected static int FindFirstFreeLayer(IObjectScope scope, int startLayer, ObjectId parentId,
            FrameSpan window, ICollection<ObjectId> ignored = null)
            => LayerMath.FindFirstFreeLayer(scope, startLayer, parentId, window, ignored);

        protected abstract void UpdateCreatedObject(TObject obj);
    }
}