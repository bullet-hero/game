using System.Collections.Generic;
using BH.SDK.Services.Shapes;
using BH.Services.GameEditor.Models.Search;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// ShapeFacetFilter - the shape picker's four axes. It is pure by construction (it takes decoded
    /// parameters, never an id), which is what lets the whole 497-shape catalogue be swept here
    /// without a level, a registry or a panel.
    /// </summary>
    public class ShapeFacetFilterTests
    {
        private static ShapeParameters Params(ShapeForm? form = null, ShapeSlice slice = ShapeSlice.Full,
            ShapeSliceVariant variant = ShapeSliceVariant.Primary,
            ShapeThickness thickness = ShapeThickness.Filled, bool invert = false)
            => new(form ?? ShapeForm.Square, slice, variant, thickness, invert);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Default_IsAnyAndAcceptsEverything()
        {
            var filter = default(ShapeFacetFilter);

            Assert.IsTrue(filter.IsAny);
            Assert.IsTrue(filter.Accepts(Params()));
            Assert.IsTrue(filter.Accepts(Params(ShapeForm.Polygon(7), ShapeSlice.Eighth,
                ShapeSliceVariant.Second, ShapeThickness.T16, invert: true)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Form_KeepsOnlyThatForm()
        {
            var filter = default(ShapeFacetFilter).WithForm(ShapeForm.Circle);

            Assert.IsFalse(filter.IsAny);
            Assert.IsTrue(filter.Accepts(Params(ShapeForm.Circle)));
            Assert.IsFalse(filter.Accepts(Params(ShapeForm.Square)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Thickness_KeepsOnlyThatRung()
        {
            var filter = default(ShapeFacetFilter).WithThickness(ShapeThickness.T8);

            Assert.IsTrue(filter.Accepts(Params(thickness: ShapeThickness.T8)));
            Assert.IsFalse(filter.Accepts(Params(thickness: ShapeThickness.T4)));
            Assert.IsFalse(filter.Accepts(Params(thickness: ShapeThickness.Filled)));
        }

        // Filled is a legal value of the axis rather than the absence of one, so asking for it must
        // exclude every ring - the case a nullable axis gets wrong if "unset" and "Filled" are conflated.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Thickness_FilledIsAValueNotAnAbsence()
        {
            var filter = default(ShapeFacetFilter).WithThickness(ShapeThickness.Filled);

            Assert.IsFalse(filter.IsAny);
            Assert.IsTrue(filter.Accepts(Params(thickness: ShapeThickness.Filled)));
            Assert.IsFalse(filter.Accepts(Params(thickness: ShapeThickness.T2)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Invert_SeparatesTheTwoStatesAndNullKeepsBoth()
        {
            var plain = default(ShapeFacetFilter).WithInvert(false);
            var inverted = default(ShapeFacetFilter).WithInvert(true);

            Assert.IsTrue(plain.Accepts(Params(invert: false)));
            Assert.IsFalse(plain.Accepts(Params(invert: true)));

            Assert.IsTrue(inverted.Accepts(Params(invert: true)));
            Assert.IsFalse(inverted.Accepts(Params(invert: false)));

            Assert.IsTrue(inverted.WithInvert(null).Accepts(Params(invert: false)));
            Assert.IsTrue(inverted.WithInvert(null).Accepts(Params(invert: true)));
        }

        // The pair the variant field exists for: two quarters of the same form that are genuinely
        // different shapes, so the sector control has to tell them apart.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Sector_TellsTheTwoQuartersApart()
        {
            var first = default(ShapeFacetFilter)
                .WithSector(ShapeSlice.Quarter, ShapeSliceVariant.Primary);
            var second = default(ShapeFacetFilter)
                .WithSector(ShapeSlice.Quarter, ShapeSliceVariant.Second);

            var primary = Params(ShapeForm.Polygon(5), ShapeSlice.Quarter, ShapeSliceVariant.Primary);
            var other = Params(ShapeForm.Polygon(5), ShapeSlice.Quarter, ShapeSliceVariant.Second);

            Assert.IsTrue(first.Accepts(primary));
            Assert.IsFalse(first.Accepts(other));

            Assert.IsTrue(second.Accepts(other));
            Assert.IsFalse(second.Accepts(primary));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Sector_ClearingBothHalvesAtOnceRestoresAny()
        {
            var filter = default(ShapeFacetFilter)
                .WithSector(ShapeSlice.Half, ShapeSliceVariant.Primary)
                .WithSector(null, null);

            Assert.IsTrue(filter.IsAny);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Axes_CombineAsAnAnd()
        {
            var filter = default(ShapeFacetFilter)
                .WithForm(ShapeForm.Circle)
                .WithThickness(ShapeThickness.T4)
                .WithInvert(true);

            Assert.IsTrue(filter.Accepts(Params(ShapeForm.Circle, thickness: ShapeThickness.T4, invert: true)));
            Assert.IsFalse(filter.Accepts(Params(ShapeForm.Circle, thickness: ShapeThickness.T4)),
                "the invert axis still has to agree");
            Assert.IsFalse(filter.Accepts(Params(ShapeForm.Square, thickness: ShapeThickness.T4, invert: true)),
                "the form axis still has to agree");
        }

        // The sweep a person cannot do by eye: every entry of the shipped catalogue, filtered by its
        // own four axes, has to leave exactly itself. That is what makes the picker's promise true -
        // narrowing every axis names one shape, never two and never none.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryCatalogueEntry_IsNamedExactlyByItsOwnAxes()
        {
            var catalogue = new List<ShapeParameters>(ShapeCatalogService.EnumerateCatalog());
            Assert.Greater(catalogue.Count, 0, "the catalogue enumerates nothing");

            for (var i = 0; i < catalogue.Count; i++)
            {
                var target = catalogue[i];

                var filter = default(ShapeFacetFilter)
                    .WithForm(target.Form)
                    .WithSector(target.Slice, target.Variant)
                    .WithThickness(target.Thickness)
                    .WithInvert(target.Invert);

                var matches = 0;
                for (var j = 0; j < catalogue.Count; j++)
                {
                    if (filter.Accepts(catalogue[j])) matches++;
                }

                Assert.AreEqual(1, matches,
                    $"{ShapeCatalogService.GetName(target)} is not uniquely named by its own axes");
            }
        }

        // Every axis value the bar can offer comes out of the catalogue, so each one has to actually
        // reach something - an option that finds nothing at every setting is a dead button.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryOfferedThickness_ReachesSomeShape()
        {
            var catalogue = new List<ShapeParameters>(ShapeCatalogService.EnumerateCatalog());

            foreach (var thickness in ShapeCatalogService.Thicknesses)
            {
                var filter = default(ShapeFacetFilter).WithThickness(thickness);

                var any = false;
                for (var i = 0; i < catalogue.Count && !any; i++) any = filter.Accepts(catalogue[i]);

                Assert.IsTrue(any, $"no shape has thickness {thickness}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryOfferedForm_ReachesSomeShape()
        {
            var catalogue = new List<ShapeParameters>(ShapeCatalogService.EnumerateCatalog());

            foreach (var form in ShapeCatalogService.EnumerateForms())
            {
                var filter = default(ShapeFacetFilter).WithForm(form);

                var any = false;
                for (var i = 0; i < catalogue.Count && !any; i++) any = filter.Accepts(catalogue[i]);

                Assert.IsTrue(any, $"no shape has form {form.Name}");
            }
        }
    }
}
