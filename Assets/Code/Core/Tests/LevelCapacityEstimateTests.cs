using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // THE ESTIMATE HAS TO BE EXACT, not merely close: it exists so the build sweep never reallocates,
    // and what it has to predict is not the keyframe COUNT but what NativeFlattenedList reserves for
    // a sub-list, which is max(count, ElementCapacity). Under-counting quietly restores the doubling
    // it was written to remove, and nothing else in the project would notice.
    public class LevelCapacityEstimateTests
    {
        private const int ElementCapacity = 4;

        private static Level CreateLevel()
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Settings.FrameDuration = 600;
            return level;
        }

        private static T Add<T>(Level level, T obj) where T : RectObject
        {
            obj.ObjectId = new ObjectId(level.Game.Objects.Count + 1);
            level.Game.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnEmptyLevel_CostsNothing()
        {
            var estimate = LevelCapacityEstimate.Measure(CreateLevel(), ElementCapacity);

            Assert.AreEqual(0, estimate.Objects);
            Assert.AreEqual(0, estimate.Positions);
        }

        // A field with no keyframes at all still gets a sub-list, and that sub-list still reserves
        // the full default - which is exactly the case an element count would have missed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AKeylessObject_StillCostsOneDefaultSubListPerField()
        {
            var level = CreateLevel();
            Add(level, new RectObject());

            var estimate = LevelCapacityEstimate.Measure(level, ElementCapacity);

            Assert.AreEqual(1, estimate.Objects);
            Assert.AreEqual(ElementCapacity, estimate.Positions);
            Assert.AreEqual(ElementCapacity, estimate.Pivots);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AFieldPastTheDefault_CostsItsOwnLength()
        {
            var level = CreateLevel();
            var obj = Add(level, new RectObject());
            for (var i = 0; i < ElementCapacity * 3; i++)
                obj.Positions.Add(new PosKey());

            var estimate = LevelCapacityEstimate.Measure(level, ElementCapacity);

            Assert.AreEqual(ElementCapacity * 3, estimate.Positions);
            Assert.AreEqual(ElementCapacity, estimate.Rotations, "the other fields are untouched");
        }

        // Every object is a rect, but only a shape is a shape - the per-type groups are sized off
        // their own populations, the way the build writes them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TypesAreCountedIntoTheirOwnGroups()
        {
            var level = CreateLevel();
            Add(level, new RectObject());
            Add(level, new ShapeObject());
            Add(level, new ShapeObject());
            Add(level, new TextObject());
            Add(level, new EffectObject());

            var estimate = LevelCapacityEstimate.Measure(level, ElementCapacity);

            Assert.AreEqual(5, estimate.Objects);
            Assert.AreEqual(2, estimate.Shapes);
            Assert.AreEqual(1, estimate.Texts);
            Assert.AreEqual(1, estimate.Effects);

            Assert.AreEqual(ElementCapacity * 5, estimate.Positions, "a rect field belongs to all of them");
            Assert.AreEqual(ElementCapacity * 2, estimate.ShapeColors);
            Assert.AreEqual(ElementCapacity, estimate.TextColors);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ANullLevel_IsNotAFailure()
        {
            Assert.AreEqual(0, LevelCapacityEstimate.Measure(null, ElementCapacity).Objects);
        }
    }
}
