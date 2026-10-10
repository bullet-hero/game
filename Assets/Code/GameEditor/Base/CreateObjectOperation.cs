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
    // Non-generic surface of every creation, like IKeyframeOperation: a caller creating one of several types
    // from one code path cannot name TObject, and needs only the frame, the parent and the position.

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

        // Seeded inside the creation, not by a later keyframe op: "create it right here" is ONE undo step,
        // and a caller adding the key itself would need the new id, which exists only after the commit.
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

        public override bool WasRefused => _refused;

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

        // Right-click-to-create: the free-layer search starts at the clicked lane instead of DefaultLayer.
        // `ignoredLayerOwners` (objects FOLDED out of that timeline) count as free: hidden rows read empty,
        // and climbing over them dropped a new object far below a folded prefab. Overlap there is legal.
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

                // The object's first frame: as a LOCAL frame that is FrameRules.MinFrame, since Positions are
                // stored local to the span.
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

        // A new object with a parent spans it, anchored at both ends; a root keeps SecondsExists from the
        // given frame. Never a whole-level window: LayerMath would stack every new object one layer higher.
        // Inside a template the parent is always resolved (Prefab.Root), even with the reference unset.
        private FrameSpan ResolveNewSpan(IObjectScope scope, Level level, int framerate)
        {
            var parentId = _parentId.IsNotNull() || scope is not Prefab ? _parentId : ObjectId.PrefabRoot;
            if (scope.TryGetObject(parentId, out var parent) && parent != null)
                return parent.Span.WithAnchors(FrameAnchor.Start | FrameAnchor.End);

            // SecondsExists becomes a DURATION in frames from the creation frame, not clamped to the level.
            var frameDuration = FrameUtils.ToFrameCount(SecondsExists, framerate);

            // A template's timeline is Prefab.Root.Span, not a scope field. Unreachable while a template
            // always answers above; kept so this fallback does not depend on that.
            var scopeDuration = scope is Prefab template
                ? template.Root.Span.FrameDuration
                : level.Settings.FrameDuration;

            return FrameSpanFitMath.Fit(new FrameSpan(_startFrame, frameDuration),
                FrameSpanFitMath.GetScopeSpan(scopeDuration));
        }

        // Toolbar/hierarchy creates search from DefaultLayer, timeline right-click from the clicked lane.
        // Protected so GameEditor.Tests can reach it through a subclass wrapper; the search itself is Core's
        // LayerMath.
        protected static int FindFirstFreeLayer(IObjectScope scope, int startLayer, ObjectId parentId,
            FrameSpan window, ICollection<ObjectId> ignored = null)
            => LayerMath.FindFirstFreeLayer(scope, startLayer, parentId, window, ignored);

        protected abstract void UpdateCreatedObject(TObject obj);
    }
}