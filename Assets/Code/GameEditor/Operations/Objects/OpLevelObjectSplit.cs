using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.GameEditor.Values;
using BH.SDK.Generators.Modifiers;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;
using BH.SDK.Rules;
using BH.SDK.Utils;

namespace BH.GameEditor.Operations.Objects
{
    // Scissors: a cut clip cuts its whole subtree at one GLOBAL frame, each object on its resolved span.
    // Order is load-bearing: classify BEFORE mutating; make the right half with MaterializePreserving
    // (Materialize shifts and hunts a layer); mint the copies ONCE and cache them, as OpLevelPasteObjects.

    /// <summary> Cuts an object and everything under it in two at one global frame. </summary>
    public class OpLevelObjectSplit : LevelEditorOperation, IObjectTargetedOperation
    {
        public const string PrefabRefusal =
            "A prefab's own content cannot be cut here - cut the placement itself, or edit the template.";

        public ObjectId ObjectId;
        public int CutFrame;

        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private OperationValueCached<List<RectObject>> _createdCache = new();

        // The left halves as they were right before this application, and the objects that turned
        // out to live entirely in the right half and were therefore removed from the scope (their
        // copy took over). Both are restored verbatim by Undo.
        private readonly Dictionary<ObjectId, RectObject> _leftSnapshots = new();
        private readonly List<RectObject> _movedWhole = new();

        // Every early return in Redo comes before the first write, so a refusal changed nothing.
        private bool _refused;

        public override bool WasRefused => _refused;

        public override string OperationNameKey => "op_level_object_split";

        public void Init(ObjectId objectId, int cutFrame)
        {
            ObjectId = objectId;
            CutFrame = cutFrame;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            CutFrame = FrameRules.NoFrame;
            _createdCache.Reset();
            _leftSnapshots.Clear();
            _movedWhole.Clear();
            _refused = false;
        }

        /// <summary> What the cut created - valid right after Execute, for re-selecting it. </summary>
        public IReadOnlyList<RectObject> Created => _createdCache.Initialized ? _createdCache.Get() : null;

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;
            var framerate = level.Settings.Fps;
            _refused = true;

            if (!scope.Objects.TryGetValue(ObjectId, out var root)) return;

            if (!CanCut(scope, ObjectId))
            {
                BHLogger.LogWarning(PrefabRefusal);
                return;
            }

            var sides = ClassifySubtree(scope, root);
            if (!sides.TryGetValue(ObjectId, out var rootSide) || rootSide != SplitSide.Both)
            {
                BHLogger.LogWarning($"Frame {CutFrame} is not inside what object {ObjectId} plays as - nothing to cut.");
                return;
            }

            List<RectObject> created;
            if (_createdCache.Initialized)
            {
                created = _createdCache.Get();
                for (var i = 0; i < created.Count; i++)
                    scope.Objects.Add(created[i].ObjectId, created[i]);
            }
            else
            {
                var source = ObjectSubtreeUtils.Collect(scope, new[] { ObjectId });
                DropUncutSides(source, sides);
                if (source.Count == 0) return;

                // Reserved for the whole right half before a single copy is written - a cut that
                // minted part of a subtree and then refused would leave the object split into
                // something neither half of it. Nothing is cached yet, so Undo is already a no-op.
                var counter = TargetCounter ?? (IObjectIdCounter)level.Settings;
                if (!ObjectIdBudget.TryReserve(counter, source.Count, "Splitting an object")) return;

                foreach (var pair in source)
                    MakeRightHalf(pair.Value, sides[pair.Key]);

                created = new List<RectObject>(source.Count);
                ObjectSubtreeUtils.MaterializePreserving(source, scope, counter,
                    root.ParentObjectId, created);
                _createdCache.Set(created);
            }

            _refused = false;
            MakeLeftHalves(scope, sides, syncLevelState, framerate, ref levelState);

            if (syncLevelState)
            {
                for (var i = 0; i < created.Count; i++)
                    StateBuilder.AddObject(created[i], scope, ref levelState, framerate);
            }

            // After the copies are in scope: a placement's materialized children are minted from the
            // same counter and parented to the copy, so the copy has to exist first.
            for (var i = 0; i < created.Count; i++)
            {
                if (created[i] is not PrefabObject placement) continue;
                if (!placement.PrefabId.IsEnabled()) continue;

                PrefabMaterializer.MaterializePlacement(placement, scope,
                    TargetCounter ?? level.Settings, level, syncLevelState, ref levelState);
            }

            if (syncLevelState) SpanStateResync.Resync(scope, ObjectId, ref levelState);
        }

        // A placement is cuttable (its in-point, PlacementOffset, makes two halves one template read from two
        // points); a materialized child is not (rebuilt on Resync, its override key is a template-inner id).
        // Public static: timelines ask BEFORE offering the gesture, as a refusal in Redo leaves a no-op step.

        /// <summary> Whether Scissors may cut this object at all. </summary>
        public static bool CanCut(IObjectScope scope, ObjectId objectId)
        {
            if (scope == null || !scope.Objects.TryGetValue(objectId, out _)) return false;

            return !BH.Core.Services.PrefabMaterializer.TryFindOwningPlacement(scope, objectId, out _);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;
            var framerate = level.Settings.Fps;

            if (_createdCache.Initialized)
            {
                var created = _createdCache.Get();
                for (var i = 0; i < created.Count; i++)
                {
                    if (created[i] is not PrefabObject placement) continue;
                    PrefabMaterializer.DestroyPlacement(placement, scope, syncLevelState, ref levelState);
                }

                for (var i = 0; i < created.Count; i++)
                {
                    scope.Objects.Remove(created[i].ObjectId);
                    if (syncLevelState) StateBuilder.RemoveObject(created[i].ObjectId, ref levelState);
                }
            }

            // Restoring by instance rather than by field, the way OpLevelChangeObjectType does: a
            // cut drops keyframes, and ObjectTracks can move or remove one but never put it back.
            foreach (var pair in _leftSnapshots)
            {
                scope.Objects.Remove(pair.Key);
                scope.Objects.Add(pair.Key, pair.Value);
                if (!syncLevelState) continue;

                StateBuilder.RemoveObject(pair.Key, ref levelState);
                StateBuilder.AddObject(pair.Value, scope, ref levelState, framerate);
            }
            _leftSnapshots.Clear();

            for (var i = 0; i < _movedWhole.Count; i++)
            {
                var moved = _movedWhole[i];
                scope.Objects.Add(moved.ObjectId, moved);
                if (syncLevelState) StateBuilder.AddObject(moved, scope, ref levelState, framerate);
            }
            _movedWhole.Clear();

            if (syncLevelState) SpanStateResync.Resync(scope, ObjectId, ref levelState);
        }

        // ==================== Classification ====================

        // Judged on the RESOLVED span (what the object actually plays as), never on the authored
        // one: an object whose parent already clips it away plays on no frame at all, and cutting
        // numbers nothing renders would silently duplicate invisible content.
        private Dictionary<ObjectId, SplitSide> ClassifySubtree(IObjectScope scope, RectObject root)
        {
            var result = new Dictionary<ObjectId, SplitSide>();
            var cache = new Dictionary<ObjectId, FrameSpan>();

            // A MATERIALIZED COPY IS NOT CLASSIFIED: cutting one would leave its placement's ObjectIds naming
            // a gone object for a subtree the next resync rewrites. Absent here, DropUncutSides and
            // MakeLeftHalves skip it. Scope-wide, as CanCut refuses a cut rooted at a copy.
            var copies = new HashSet<ObjectId>();
            PrefabVirtualizationUtils.CollectMaterializedChildIds(scope.Objects, copies);

            Add(root.ObjectId);
            var subtree = FrameSpanFitMath.GetSubtreeTopDown(scope, root.ObjectId);
            for (var i = 0; i < subtree.Count; i++) Add(subtree[i]);

            return result;

            void Add(ObjectId id)
            {
                if (result.ContainsKey(id) || copies.Contains(id)) return;
                result[id] = FrameSpanFitMath.TryResolve(scope, id, cache, out var resolved)
                    ? ObjectSplitMath.Classify(resolved, CutFrame)
                    : SplitSide.None;
            }
        }

        // A copy is kept only for an object the cut reaches; dropping the rest orphans none (a child of a
        // wholly-left object is left of the cut too).
        private static void DropUncutSides(Dictionary<ObjectId, RectObject> source,
            IReadOnlyDictionary<ObjectId, SplitSide> sides)
        {
            var drop = new List<ObjectId>();
            foreach (var pair in source)
            {
                if (!sides.TryGetValue(pair.Key, out var side)) side = SplitSide.None;
                if (side is SplitSide.LeftOnly or SplitSide.None) drop.Add(pair.Key);
            }

            for (var i = 0; i < drop.Count; i++) source.Remove(drop[i]);
        }

        // ==================== The two halves ====================

        // Written through ModificationRecorder, not an EditObjectOperation (many objects). Undo needs
        // nothing: both halves' Modifications return with the instances.
        private static void RecordPlacementLength(PrefabObject placement)
        {
            if (placement.PrefabId.IsEnabled() == false) return;

            var key = new ModificationKey(ObjectId.PrefabRoot, ModificationFields.PlacementDuration);
            placement.Modifications[key] = new Modification(key, (object)placement.Span.FrameDuration);
        }

        private void MakeRightHalf(RectObject copy, SplitSide side)
        {
            if (side != SplitSide.Both) return; // RightOnly keeps everything it already had

            var authored = copy.Span;

            // A placement pays for a later start with a deeper in-point: its tracks are template copies read
            // from Span.StartFrame - PlacementOffset, so one delta on both keeps every frame. No keyframe is
            // touched.
            if (copy is PrefabObject placement)
            {
                PlacementTrimMath.SplitPlacement(authored, placement.PlacementOffset, CutFrame,
                    out _, out var rightSpan, out var rightOffset);

                placement.Span = rightSpan;
                placement.PlacementOffset = rightOffset;
                RecordPlacementLength(placement);
                return;
            }

            ObjectSplitMath.SplitSpan(authored, CutFrame, out _, out var right);
            copy.Span = right;

            // Downward, because dropping an entry shifts every index after it - Track.Count is a
            // snapshot taken when the track was handed over (see ObjectTracks.Track.RemoveAt).
            foreach (var track in ObjectTracks.Of(copy, ObjectTrackMask.All))
            {
                for (var i = track.Count - 1; i >= 0; i--)
                {
                    if (ObjectSplitMath.MapKeyframe(authored, CutFrame, track.FrameAt(i), out var rightLocal))
                        track.SetFrameAt(i, rightLocal);
                    else track.RemoveAt(i);
                }
            }
        }

        private void MakeLeftHalves(IObjectScope scope, IReadOnlyDictionary<ObjectId, SplitSide> sides,
            bool syncLevelState, int framerate, ref LevelState levelState)
        {
            foreach (var pair in sides)
            {
                if (!scope.Objects.TryGetValue(pair.Key, out var obj)) continue;

                switch (pair.Value)
                {
                    case SplitSide.RightOnly:
                        // Its copy took over on the other side of the cut, so the original would be
                        // a second, identical object parented to a half that no longer covers it.
                        _movedWhole.Add(obj);
                        scope.Objects.Remove(pair.Key);
                        if (syncLevelState) StateBuilder.RemoveObject(pair.Key, ref levelState);
                        break;

                    case SplitSide.Both:
                    {
                        _leftSnapshots[pair.Key] = obj.Copy();

                        var authored = obj.Span;
                        ObjectSplitMath.SplitSpan(authored, CutFrame, out var left, out _);
                        obj.Span = left;

                        // The left half keeps its own start and its own in-point; only its length
                        // moved, and a placement's length is an override or it is undone by the next
                        // ApplyRoot. Its keyframes are the template's, so the loop below is skipped.
                        if (obj is PrefabObject leftPlacement)
                        {
                            RecordPlacementLength(leftPlacement);

                            if (!syncLevelState) break;
                            StateBuilder.RemoveObject(pair.Key, ref levelState);
                            StateBuilder.AddObject(obj, scope, ref levelState, framerate);
                            break;
                        }

                        foreach (var track in ObjectTracks.Of(obj, ObjectTrackMask.All))
                            for (var i = track.Count - 1; i >= 0; i--)
                                if (ObjectSplitMath.MapKeyframe(authored, CutFrame, track.FrameAt(i), out _))
                                    track.RemoveAt(i);

                        if (!syncLevelState) break;
                        StateBuilder.RemoveObject(pair.Key, ref levelState);
                        StateBuilder.AddObject(obj, scope, ref levelState, framerate);
                        break;
                    }
                }
            }
        }
    }
}
