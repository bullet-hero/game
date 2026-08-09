using BH.GamePlayer.Utils;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // Inputs are built as layer * LayerCoefficient rather than as literal z values, so the sign
    // convention stays owned by ValueRules alone - flipping the coefficient must not require
    // rewriting these expectations, only re-running them.
    public class SortingOrderMathTests
    {
        private static float Z(float layer) => layer * ValueRules.LayerCoefficient;

        /// <summary> The baseline layer maps onto the order every non-text renderer already has. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromLayerPosition_BaseLayer_IsZero()
        {
            Assert.AreEqual(0, SortingOrderMath.FromLayerPosition(Z(0f)));
        }

        /// <summary> A layer round-trips into the same number, sign included. </summary>
        [Test]
        [TestCase(5f, 5)]
        [TestCase(-3f, -3)]
        [TestCase(ValueRules.MinLayer, ValueRules.MinLayer)]
        [TestCase(ValueRules.MaxLayer, ValueRules.MaxLayer)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromLayerPosition_RoundTripsAuthoredLayers(float layer, int expected)
        {
            Assert.AreEqual(expected, SortingOrderMath.FromLayerPosition(Z(layer)));
        }

        // Ordering is the whole point of the conversion - a mapping that clamped or rounded the
        // wrong way would still pass the round-trip cases above while silently reversing which text
        // draws on top.

        /// <summary> A higher layer always yields a strictly higher order across the authored range. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FromLayerPosition_PreservesOrderingAcrossTheAuthoredRange()
        {
            var previous = SortingOrderMath.FromLayerPosition(Z(ValueRules.MinLayer));

            for (var layer = ValueRules.MinLayer + 1; layer <= ValueRules.MaxLayer; layer++)
            {
                var current = SortingOrderMath.FromLayerPosition(Z(layer));
                Assert.Greater(current, previous, $"layer {layer} must outrank layer {layer - 1}");
                previous = current;
            }
        }

        /// <summary> Sub-layer differences collapse onto one order - they share a depth, so no
        /// ordering between them exists to preserve, and batching them together is correct. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromLayerPosition_CollapsesSubLayerDeltas()
        {
            var order = SortingOrderMath.FromLayerPosition(Z(4f));

            Assert.AreEqual(order, SortingOrderMath.FromLayerPosition(Z(4f + ValueRules.MinLayerDelta)));
            Assert.AreEqual(order, SortingOrderMath.FromLayerPosition(Z(4f - ValueRules.MinLayerDelta)));
        }

        /// <summary> Anything past the short Unity stores the order in is clamped, never wrapped -
        /// wrapping would put the frontmost text behind everything. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromLayerPosition_ClampsOutsideTheShortRange()
        {
            Assert.AreEqual(SortingOrderMath.MaxSortingOrder,
                SortingOrderMath.FromLayerPosition(Z(1_000_000f)));
            Assert.AreEqual(SortingOrderMath.MinSortingOrder,
                SortingOrderMath.FromLayerPosition(Z(-1_000_000f)));
        }
    }
}
