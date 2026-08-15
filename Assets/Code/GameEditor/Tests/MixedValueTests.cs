using BH.GameEditor.Composites.Fields;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // "Do the selected targets agree" is asked once per field on every inspector refresh, so the
    // interesting cases are the degenerate ones: nothing bound, one target, and a disagreement that
    // is confined to a single component of a multi-field value.
    public class MixedValueTests
    {
        private readonly struct Point
        {
            public readonly float X;
            public readonly float Y;
            public readonly string Kind;

            public Point(float x, float y, string kind = "value")
            {
                X = x;
                Y = y;
                Kind = kind;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGetCommon_EmptySet_AgreesOnDefault()
        {
            var agreed = MixedValue.TryGetCommon(new Point[0], p => p.X, out var common);

            Assert.IsTrue(agreed, "nothing bound has nothing to disagree about");
            Assert.AreEqual(0f, common);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGetCommon_SingleItem_ReportsItsOwnValue()
        {
            var agreed = MixedValue.TryGetCommon(new[] { new Point(8f, 3f) }, p => p.X, out var common);

            Assert.IsTrue(agreed);
            Assert.AreEqual(8f, common);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryGetCommon_AllEqual_ReportsTheSharedValue()
        {
            var items = new[] { new Point(8f, 1f), new Point(8f, 2f), new Point(8f, 3f) };

            Assert.IsTrue(MixedValue.TryGetCommon(items, p => p.X, out var common));
            Assert.AreEqual(8f, common);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryGetCommon_Disagreement_ReportsFalse()
        {
            var items = new[] { new Point(8f, 1f), new Point(9f, 1f) };

            Assert.IsFalse(MixedValue.TryGetCommon(items, p => p.X, out _));
        }

        // The whole reason the mask exists: a shared X beside a differing Y has to read as "8" and
        // a dash, not as two dashes.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Mask_IsPerComponent()
        {
            var items = new[] { new Point(8f, 1f), new Point(8f, 2f), new Point(8f, 3f) };

            var mask = MixedValue.Mask(items, p => p.X, p => p.Y);

            Assert.AreEqual(ValueMixedMask.Y, mask);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Mask_AllAgreeing_IsNone()
        {
            var items = new[] { new Point(8f, 1f), new Point(8f, 1f) };

            Assert.AreEqual(ValueMixedMask.None, MixedValue.Mask(items, p => p.X, p => p.Y));
        }

        // The polymorphic variant is a fourth axis, independent of the numbers underneath it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WithType_AddsTypeOnly_WhenTheVariantsDiffer()
        {
            var items = new[] { new Point(8f, 1f), new Point(8f, 1f, "random") };

            var mask = MixedValue.Mask(items, p => p.X, p => p.Y).WithType(items, p => p.Kind);

            Assert.AreEqual(ValueMixedMask.Type, mask);
        }
    }
}
