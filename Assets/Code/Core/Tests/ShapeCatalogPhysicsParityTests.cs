using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Data;
using BH.SDK.Services.Shapes;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The SDK catalogue against the same shape built through PhysicsComposer, comparing coverage. The 15%
    // tolerance is wide on purpose (coarse oracle, largest gap 10.1%): measurements in
    // Docs/Architecture/SHAPE_GENERATION.md. Do not tighten without re-measuring.
    public class ShapeCatalogPhysicsParityTests
    {
        private const float OuterRadius = 0.5f;
        private const float Tolerance = 0.15f;

        private static float Area(CompositeShape shape)
        {
            var area = 0f;
            for (var i = 0; i + 2 < shape.Indices.Count; i += 3)
            {
                var a = shape.Vertices[shape.Indices[i]];
                var b = shape.Vertices[shape.Indices[i + 1]];
                var c = shape.Vertices[shape.Indices[i + 2]];
                area += Math.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) * 0.5f;
            }
            return area;
        }

        private static float InnerRadius(ShapeThickness thickness)
            => OuterRadius * (1f - new ShapeParameters(ShapeForm.Circle, thickness: thickness).ThicknessFraction);

        private static int Denominator(ShapeSlice slice) => slice switch
        {
            ShapeSlice.Half => 2,
            ShapeSlice.Quarter => 4,
            ShapeSlice.Eighth => 8,
            _ => 1,
        };

        private static IEnumerable<TestCaseData> Cases()
        {
            var slices = new[]
            {
                ShapeSlice.Full, ShapeSlice.Half, ShapeSlice.Quarter, ShapeSlice.Eighth,
            };
            var thicknesses = new[]
            {
                ShapeThickness.Filled, ShapeThickness.T2, ShapeThickness.T4, ShapeThickness.T8,
            };

            foreach (var slice in slices)
            foreach (var thickness in thicknesses)
            foreach (var invert in new[] { false, true })
            {
                var parameters = new ShapeParameters(ShapeForm.Circle, slice,
                    ShapeSliceVariant.Primary, thickness, invert);

                yield return new TestCaseData(parameters)
                    .SetName($"Parity_{ShapeCatalogService.GetName(parameters)}");
            }
        }

        [TestCaseSource(nameof(Cases))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void GeneratedCircle_CoversWhatTheBooleanSolverSays(ShapeParameters parameters)
        {
            var generated = ShapeCatalogService.Build(parameters);
            Assert.IsNotNull(generated, "the catalogue built nothing");

            var reference = ShapeComposerReference.Build(OuterRadius,
                parameters.IsRing ? InnerRadius(parameters.Thickness) : 0f,
                Denominator(parameters.Slice), parameters.Invert);

            Assert.IsNotEmpty(reference, "the composer built nothing to compare against");

            var generatedArea = Area(generated);
            var referenceArea = ShapeComposerReference.GetArea(reference);

            Assert.AreEqual(referenceArea, generatedArea, Math.Max(referenceArea * Tolerance, 0.002f),
                $"{ShapeCatalogService.GetName(parameters)}: the two implementations disagree " +
                $"(generated {generatedArea:0.0000}, composer {referenceArea:0.0000})");
        }
    }
}
