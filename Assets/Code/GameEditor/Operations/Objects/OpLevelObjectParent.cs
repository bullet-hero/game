using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectParent : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_parent";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;

        private ObjectId _newParentId;
        private ObjectId _cachedOldParentId;

        // Iron rule: a parent must span the entire lifetime of its child, so assigning a new
        // parent may need to stretch it (and, transitively, its own ancestors) to cover the
        // child's [StartFrame, EndFrame]. Cached here (parallel lists) so Undo can restore
        // exactly what changed, in one atomic undo step alongside the parent reassignment.
        private readonly List<ObjectId> _stretchedAncestorIds = new();
        private readonly List<int> _stretchedAncestorStarts = new();
        private readonly List<int> _stretchedAncestorEnds = new();

        public void Init(ObjectId objectId, ObjectId newParentId)
        {
            ObjectId = objectId;
            _newParentId = newParentId;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _newParentId = ObjectId.Null;
            _cachedOldParentId = ObjectId.Null;
            _stretchedAncestorIds.Clear();
            _stretchedAncestorStarts.Clear();
            _stretchedAncestorEnds.Clear();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var child = level.Game.Objects[ObjectId];
            _cachedOldParentId = child.ParentObjectId;

            child.ParentObjectId = _newParentId;
            levelState.Ids.Id2ParentId[ObjectId] = _newParentId;

            _stretchedAncestorIds.Clear();
            _stretchedAncestorStarts.Clear();
            _stretchedAncestorEnds.Clear();
            StretchAncestors(level, ref levelState, _newParentId, child.StartFrame, child.EndFrame);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            for (var i = _stretchedAncestorIds.Count - 1; i >= 0; i--)
                SetFrameRange(level, ref levelState, _stretchedAncestorIds[i], _stretchedAncestorStarts[i], _stretchedAncestorEnds[i]);

            var child = level.Game.Objects[ObjectId];
            child.ParentObjectId = _cachedOldParentId;
            levelState.Ids.Id2ParentId[ObjectId] = _cachedOldParentId;
        }

        // Walks the ancestor chain starting at the new parent, stretching each one that doesn't
        // already cover [minStart, maxEnd] and propagating the (possibly grown) range further up
        // — stops as soon as an ancestor already covers it, since by the same invariant everything
        // above it must already cover it too.
        private void StretchAncestors(Level level, ref LevelState levelState, ObjectId startAncestorId, int minStart, int maxEnd)
        {
            var currentId = startAncestorId;
            while (currentId.IsValid())
            {
                if (!level.Game.Objects.TryGetValue(currentId, out var ancestor)) break;

                var newStart = math.min(ancestor.StartFrame, minStart);
                var newEnd = math.max(ancestor.EndFrame, maxEnd);

                if (newStart == ancestor.StartFrame && newEnd == ancestor.EndFrame)
                    break;

                _stretchedAncestorIds.Add(currentId);
                _stretchedAncestorStarts.Add(ancestor.StartFrame);
                _stretchedAncestorEnds.Add(ancestor.EndFrame);

                SetFrameRange(level, ref levelState, currentId, newStart, newEnd);

                minStart = newStart;
                maxEnd = newEnd;
                currentId = ancestor.ParentObjectId;
            }
        }
        private static void SetFrameRange(Level level, ref LevelState levelState, ObjectId objectId, int start, int end)
        {
            var obj = level.Game.Objects[objectId];
            obj.StartFrame = start;
            obj.EndFrame = end;

            levelState.Ids.Frame2Id.Remove(objectId);
            levelState.Ids.Frame2Id.Add(start, end, objectId);
        }
    }
}
