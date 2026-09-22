using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // A MOVE CARRIES PLACEMENTS AND NOTHING USED TO RE-MINT WHAT THEY PLACE. LevelEditor asked one
    // question - "is the object this operation NAMES a placement?" - which answered a drag of the
    // placement itself and missed a drag of any group holding one, even though the two move the very
    // same field: PrefabMaterializer.ApplyPlacementFrameOffset reads placement.Span.StartFrame, so a
    // carried placement's copies are as stale as a dragged one's.
    //
    // What that cost was not a stale picture. The copies stayed on the frames the placement used to
    // occupy while LevelState's other half already answered with the new ones (Frame2Id takes the
    // RESOLVED span, RectInstance.startFrame stays AUTHORED), so an anchored copy was drawn before
    // its own start - the "Frame must be at least 1" assertion out of BuildInstancesJob, once per
    // frame for the rest of the session. One frame LEFT was enough; any distance RIGHT merely slid
    // the animation, which is why the gesture that found it looked harmless until it was repeated
    // in the other direction.
    //
    // Driven against a Prefab as TargetScope for OpLevelObjectPrefabFlattenTests' reason: the
    // operation skips its LevelState writes when the pinned scope is not level.Game, so the model
    // half runs with no native collections behind it - and the resync this fixture is about is a
    // pure model operation either way.
    public class CarriedPlacementResyncTests
    {
        private const int GroupStart = 20;
        private const int PlacementStart = 30;
        private const int Delta = -5;

        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            // A REAL ResourceSettings: ResyncRecursive reads PrefabsMaxInheritanceLevel off it, and
            // a null one makes the resync this fixture asserts on do nothing at all.
            var materializer = new PrefabMaterializer(builder,
                ScriptableObject.CreateInstance<ResourceSettings>());
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        // INNER holds one object; OUTER holds a plain group with a placement of INNER under it. The
        // group is what the drag targets, so nothing in the operation ever names a placement.
        private static Level BuildLevel(out Prefab outer, out ObjectId groupId, out ObjectId placementId,
            out ObjectId copyId)
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Settings.FrameDuration = 600;

            var inner = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            var innerObjectId = inner.GetNextObjectId();
            inner.Objects.Add(innerObjectId, new RectObject
            {
                ObjectId = innerObjectId,
                Name = "inner-content",
                Span = new FrameSpan(FrameRules.MinFrame, 10),
            });
            level.Resources.Prefabs.Add(inner.PrefabId, inner);

            outer = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            level.Resources.Prefabs.Add(outer.PrefabId, outer);

            var group = new RectObject
            {
                ObjectId = outer.GetNextObjectId(),
                Name = "group",
                Span = new FrameSpan(GroupStart, 60),
            };
            outer.Objects.Add(group.ObjectId, group);
            groupId = group.ObjectId;

            var placement = new PrefabObject
            {
                ObjectId = outer.GetNextObjectId(),
                ParentObjectId = group.ObjectId,
                Name = "placement",
                Span = new FrameSpan(PlacementStart, 30),
                PrefabId = inner.PrefabId,
            };
            outer.Objects.Add(placement.ObjectId, placement);
            placementId = placement.ObjectId;

            var levelState = default(LevelState);
            MakeMaterializer().MaterializePlacement(placement, outer, outer, level, false, ref levelState);

            copyId = ObjectId.Null;
            foreach (var outerId in placement.ObjectIds.Values) copyId = outerId;

            return level;
        }

        private static PrefabMaterializer MakeMaterializer()
            => new(new LevelStateBuilder(null, null, null, null),
                ScriptableObject.CreateInstance<ResourceSettings>());

        private static void Move(LevelEditor editor, OperationPool pool, Level level, Prefab scope,
            ObjectId objectId, int deltaFrame)
        {
            var operation = pool.Get<OpLevelObjectMove>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(objectId, deltaFrame, 0);

            var levelState = default(LevelState);
            editor.Execute(operation, level, null, ref levelState);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MovingAGroup_ReMaterializesThePlacementsItCarries()
        {
            var level = BuildLevel(out var outer, out var groupId, out var placementId, out var copyId);
            using var pool = MakePool();
            using var editor = new LevelEditor(new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop), pool);

            Assert.AreEqual(PlacementStart, outer.Objects[copyId].Span.StartFrame,
                "the copy starts where the placement does before anything moves");

            Move(editor, pool, level, outer, groupId, Delta);

            Assert.AreEqual(PlacementStart + Delta, outer.Objects[placementId].Span.StartFrame);
            Assert.AreEqual(PlacementStart + Delta, outer.Objects[copyId].Span.StartFrame,
                "a carried placement's copies follow it, exactly as a dragged placement's do");
        }

        // Undo runs the same resync, and it has to: the model is back where it was, so a copy left
        // at the moved position would be the identical divergence pointing the other way.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_PutsTheCopiesBackTogetherWithThePlacement()
        {
            var level = BuildLevel(out var outer, out var groupId, out var placementId, out var copyId);
            using var pool = MakePool();
            using var editor = new LevelEditor(new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop), pool);

            Move(editor, pool, level, outer, groupId, Delta);

            var levelState = default(LevelState);
            editor.Undo(level, null, ref levelState);

            Assert.AreEqual(PlacementStart, outer.Objects[placementId].Span.StartFrame);
            Assert.AreEqual(PlacementStart, outer.Objects[copyId].Span.StartFrame);
        }

        // The seam itself, stated once: what LevelEditor reads to find those placements at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ACarriedPlacement_IsReportedByTheOperation()
        {
            var level = BuildLevel(out var outer, out var groupId, out var placementId, out var copyId);

            var operation = new OpLevelObjectMove { TargetScope = outer };
            operation.Init(groupId, Delta, 0);
            var levelState = default(LevelState);
            operation.Redo(level, null, ref levelState);

            var carried = ((ICarryingOperation)operation).CarriedObjectIds;

            CollectionAssert.Contains(new List<ObjectId>(carried), placementId);
            CollectionAssert.DoesNotContain(new List<ObjectId>(carried), copyId,
                "a materialized copy is rebuilt, never moved - see OpLevelObjectMove's header");
        }
    }
}