using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // CUTTING A PLACEMENT, and the one claim worth asserting rather than describing: the level looks
    // and plays identically across the cut. Every case here checks that as a set - which objects
    // exist, what each one plays as, and where each one's animation is read from - rather than
    // checking the two halves' numbers and hoping.
    //
    // The mechanism is PrefabObject.PlacementOffset: the right half starts later and reads its
    // template from correspondingly deeper in, so S - PlacementOffset is the same number on both
    // sides of the cut and every frame either half contributes lands where it did before. The
    // children are not copied by the cut at all - they are re-materialized from the template against
    // each half's own pair, which is why no per-child override is written.

    /// <summary> The Scissors tool on a prefab placement. </summary>
    public class PlacementSplitTests
    {
        private static PrefabMaterializer Materializer()
            => new(new LevelStateBuilder(null, null, null, null),
                ScriptableObject.CreateInstance<ResourceSettings>());

        private static Level CreateLevel()
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Settings.FrameDuration = 600;
            return level;
        }

        // THE SCOPE IS A TEMPLATE, NOT THE LEVEL, and that is the same call OpLevelPasteObjectsTests
        // makes: an operation whose scope is not level.Game skips every LevelState write, so these
        // fixtures need no native collections and no initialized state to drive a real operation.
        // It is also the nested case on its own terms - a placement inside a template is exactly
        // what Prefab Mode cuts.
        private static Prefab CreateHost(Level level)
        {
            var host = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 500 };
            host.Root.Name = "host";
            host.Root.Span = new FrameSpan(FrameRules.MinFrame, 600);
            level.Resources.Prefabs.Add(host.PrefabId, host);
            return host;
        }

        // Two inner objects at different points of the template's timeline, so a cut in the middle
        // has one on each side and the mapping is checked rather than assumed.
        private static Prefab CreateTemplate(Level level, int innerCount = 2)
        {
            var template = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            template.Root.Name = "wave";
            template.Root.Span = new FrameSpan(FrameRules.MinFrame, 60);

            for (var i = 0; i < innerCount; i++)
            {
                var inner = new ShapeObject
                {
                    ObjectId = template.GetNextObjectId(),
                    Name = "inner" + i,
                    ParentObjectId = ObjectId.PrefabRoot,
                    Span = new FrameSpan(FrameRules.MinFrame + i * 20, 15),
                };
                template.Objects.Add(inner.ObjectId, inner);
            }

            level.Resources.Prefabs.Add(template.PrefabId, template);
            return template;
        }

        private static PrefabObject Place(Level level, Prefab host, Prefab template, int start = 100)
        {
            var placement = new PrefabObject
            {
                ObjectId = host.GetNextObjectId(),
                PrefabId = template.PrefabId,
                Span = new FrameSpan(start, template.Root.Span.FrameDuration),
            };
            host.Objects.Add(placement.ObjectId, placement);

            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, host, host, level, false, ref levelState);
            return placement;
        }

        /// <summary> Every frame the level draws something on, as a set - the assertion "nothing
        /// moved" is made against this and not against the halves' own numbers. </summary>
        private static HashSet<int> PlayedFrames(Prefab host)
        {
            var played = new HashSet<int>();
            var cache = new Dictionary<ObjectId, FrameSpan>();

            foreach (var pair in host.Objects)
            {
                if (pair.Value is PrefabObject) continue; // a group node draws nothing itself
                if (!FrameSpanFitMath.TryResolve(host, pair.Key, cache, out var span)) continue;

                for (var frame = span.StartFrame; frame < span.EndFrame; frame++) played.Add(frame);
            }

            return played;
        }

        private static List<PrefabObject> Placements(Prefab host)
        {
            var result = new List<PrefabObject>();
            foreach (var obj in host.Objects.Values)
                if (obj is PrefabObject placement) result.Add(placement);
            return result;
        }

        // LevelState stays default throughout: it is a pure mirror of the model (SpanStateResync's
        // own header), and every claim here is about the model.
        private static OpLevelObjectSplit Operation(Prefab host, ObjectId objectId, int frame)
        {
            var operation = new OpLevelObjectSplit();
            operation.Init(objectId, frame);
            operation.TargetScope = host;
            operation.TargetCounter = host;
            operation.StateBuilder = new LevelStateBuilder(null, null, null, null);
            operation.PrefabMaterializer = Materializer();
            return operation;
        }

        private static void Cut(Level level, Prefab host, ObjectId objectId, int frame)
        {
            var levelState = default(LevelState);
            Operation(host, objectId, frame).Redo(level, null, ref levelState);
        }

        // ==================== What may be cut ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CanCut_APlacement_IsAllowedNow()
        {
            var level = CreateLevel();
            var host = CreateHost(level);
            var placement = Place(level, host, CreateTemplate(level));

            Assert.IsTrue(OpLevelObjectSplit.CanCut(host, placement.ObjectId));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CanCut_AMaterializedChild_IsStillRefused()
        {
            // The half of the old refusal that still holds: a second half of a copy would need a
            // template-inner id of its own, and there is nowhere for one to come from.
            var level = CreateLevel();
            var host = CreateHost(level);
            var placement = Place(level, host, CreateTemplate(level));

            foreach (var outerId in placement.ObjectIds.Values)
                Assert.IsFalse(OpLevelObjectSplit.CanCut(host, outerId));
        }

        // ==================== The cut itself ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Cut_APlacement_LeavesTheLevelPlayingTheSameFrames()
        {
            var level = CreateLevel();
            var host = CreateHost(level);
            var placement = Place(level, host, CreateTemplate(level));
            var before = PlayedFrames(host);

            Cut(level, host, placement.ObjectId, 130);

            Assert.AreEqual(2, Placements(host).Count, "one placement became two");
            CollectionAssert.AreEquivalent(before, PlayedFrames(host),
                "the level draws on exactly the frames it drew on before the cut");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Cut_APlacement_TilesTheSpanAndDeepensTheRightHalfsInPoint()
        {
            var level = CreateLevel();
            var host = CreateHost(level);
            var placement = Place(level, host, CreateTemplate(level));

            Cut(level, host, placement.ObjectId, 130);

            var halves = Placements(host);
            halves.Sort((a, b) => a.Span.StartFrame.CompareTo(b.Span.StartFrame));

            Assert.AreEqual(100, halves[0].Span.StartFrame);
            Assert.AreEqual(130, halves[0].Span.EndFrame);
            Assert.AreEqual(0, halves[0].PlacementOffset);

            Assert.AreEqual(130, halves[1].Span.StartFrame);
            Assert.AreEqual(160, halves[1].Span.EndFrame);
            Assert.AreEqual(30, halves[1].PlacementOffset, "it pays for its later start");

            // The invariant, said as arithmetic: both halves read the template from one point.
            Assert.AreEqual(halves[0].Span.StartFrame - halves[0].PlacementOffset,
                halves[1].Span.StartFrame - halves[1].PlacementOffset);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Cut_APlacement_GivesBothHalvesALengthOverride()
        {
            // Without it the next ApplyRoot puts the template's own length back on both halves and
            // the cut is undone without an undo step.
            var level = CreateLevel();
            var template = CreateTemplate(level);
            var host = CreateHost(level);
            var placement = Place(level, host, template);

            Cut(level, host, placement.ObjectId, 130);

            var key = new ModificationKey(ObjectId.PrefabRoot, ModificationFields.PlacementDuration);
            foreach (var half in Placements(host))
                Assert.IsTrue(half.Modifications.ContainsKey(key), "half at " + half.Span.StartFrame);

            var levelState = default(LevelState);
            Materializer().Resync(template.PrefabId, level, ref levelState);

            var halves = Placements(host);
            halves.Sort((a, b) => a.Span.StartFrame.CompareTo(b.Span.StartFrame));
            Assert.AreEqual(30, halves[0].Span.FrameDuration);
            Assert.AreEqual(30, halves[1].Span.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Cut_APlacement_ReMaterializesBothHalvesChildren()
        {
            // The children are never copied by the cut - ObjectSubtreeUtils.Collect leaves a
            // placement's materialized copies alone and each half mints its own from the template.
            var level = CreateLevel();
            var host = CreateHost(level);
            var placement = Place(level, host, CreateTemplate(level));
            var childrenBefore = placement.ObjectIds.Count;

            Cut(level, host, placement.ObjectId, 130);

            var outerIds = new HashSet<ObjectId>();
            foreach (var half in Placements(host))
            {
                Assert.AreEqual(childrenBefore, half.ObjectIds.Count, "each half owns a full set");
                foreach (var outerId in half.ObjectIds.Values)
                {
                    Assert.IsTrue(host.Objects.ContainsKey(outerId), "and every copy exists");
                    Assert.IsTrue(outerIds.Add(outerId), "and no id is claimed twice");
                }
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Cut_APlacement_AndUndo_PutsTheLevelBackExactly()
        {
            var level = CreateLevel();
            var host = CreateHost(level);
            var placement = Place(level, host, CreateTemplate(level));
            var before = PlayedFrames(host);
            var idsBefore = new HashSet<ObjectId>(host.Objects.Keys);

            var operation = Operation(host, placement.ObjectId, 130);

            var levelState = default(LevelState);
            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);

            // READ THROUGH THE SCOPE, NOT THROUGH THE REFERENCE THE TEST STARTED WITH. Undo restores
            // the left half by INSTANCE - a copy taken before the cut - because a cut drops keyframes
            // and ObjectTracks can move or remove one but never put it back. So the object the scope
            // holds afterwards is not the object that was cut, and anything still pointing at the
            // old one sees the halved span forever.
            var restored = Placements(host);
            Assert.AreEqual(1, restored.Count);
            Assert.AreEqual(60, restored[0].Span.FrameDuration);
            Assert.AreEqual(0, restored[0].PlacementOffset);
            CollectionAssert.AreEquivalent(idsBefore, host.Objects.Keys);
            CollectionAssert.AreEquivalent(before, PlayedFrames(host));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Cut_APlacementTwice_StillPlaysTheSameFrames()
        {
            // The in-point composes: a half cut again is still one template read from one point.
            var level = CreateLevel();
            var host = CreateHost(level);
            var placement = Place(level, host, CreateTemplate(level));
            var before = PlayedFrames(host);

            Cut(level, host, placement.ObjectId, 120);

            var right = Placements(host).Find(p => p.Span.StartFrame == 120);
            Cut(level, host, right.ObjectId, 140);

            Assert.AreEqual(3, Placements(host).Count);
            CollectionAssert.AreEquivalent(before, PlayedFrames(host));
        }
    }
}
